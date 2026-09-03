using Content.Shared.Administration.Logs;
using Content.Shared.Chemistry.Components;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;

namespace Content.Shared.Chemistry.EntitySystems;

/// <summary>
/// This handles <see cref="ReagentApplicatorComponent"/> and applying status effects with a reagent.
/// </summary>
public sealed partial class ApplicatorBottleSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private OpenableSystem _openable = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReagentApplicatorComponent, AfterInteractEvent>(OnInteract, after: new[] { typeof(OpenableSystem) });
    }

    // TODO: Move to [SubscribeLocalEvent] once "after:" can be applied.
    private void OnInteract(Entity<ReagentApplicatorComponent> entity, ref AfterInteractEvent args)
    {
        if (args.Handled)
            return;

        if (!args.CanReach || args.Target is not { Valid: true } target)
            return;

        if (TryApply(entity, target, args.User))
            args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnUtilityVerb(Entity<ReagentApplicatorComponent> entity, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || args.Target is not { Valid: true } target ||
            _openable.IsClosed(entity))
            return;

        var user = args.User;

        var verb = new UtilityVerb
        {
            Act = () => TryApply(entity, target, user),
            IconEntity = GetNetEntity(entity),
            Text = Loc.GetString(entity.Comp.VerbText),
            Message = entity.Comp.VerbTooltip == null ? null : Loc.GetString(entity.Comp.VerbTooltip),
            Disabled = !_status.CanAddStatusEffect(target, entity.Comp.Status),
        };

        args.Verbs.Add(verb);
    }

    private bool TryApply(Entity<ReagentApplicatorComponent> entity, EntityUid target, EntityUid actor)
    {
        if (_status.HasStatusEffect(target, entity.Comp.Status) // Don't allow for a massive duration
            || !_status.CanAddStatusEffect(target, entity.Comp.Status) // Can't even apply it
            || !_solutionContainer.TryGetSolution(entity.Owner, entity.Comp.Solution, out var solutionEntity, out var sol) // No solution
            || !sol.ContainsPrototype(entity.Comp.Reagent)) // No reagent
        {
            var failString = entity.Comp.Failure == null ? null : Loc.GetString(entity.Comp.Failure, ("target", target));
            _popup.PopupEntity(failString, actor, actor, PopupType.Medium);

            return false;
        }

        // Passed all checks, now actually apply the status
        var quantity = _solutionContainer.RemoveReagent(solutionEntity.Value, entity.Comp.Reagent, entity.Comp.ConsumptionUnit);
        _status.TryAddStatusEffectDuration(target, entity.Comp.Status, quantity.Double() * entity.Comp.DurationPerUnit);

        _adminLogger.Add(
            LogType.Action,
            LogImpact.Medium,
            $"{actor:actor} applied {entity.Comp.Status} to {target:subject} with {entity.Owner:tool}");

        var winString = entity.Comp.Success == null ? null : Loc.GetString(entity.Comp.Success, ("target", target));
        _popup.PopupEntity(winString, actor, PopupType.Medium);
        _audio.PlayPredicted(entity.Comp.Squeeze, entity.Owner, actor);

        return true;
    }
}
