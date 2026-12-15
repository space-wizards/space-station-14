using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Inventory;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Whitelist;
using Robust.Shared.Timing;

namespace Content.Shared.Actions;

/// <summary>
/// <see cref="ActionDrainsSatiationComponent"/>
/// </summary>
public sealed partial class ActionDrainsSatiationSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<ActionDrainsSatiationComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.Delay;
        DirtyField(ent, ent.Comp, nameof(ActionDrainsSatiationComponent.NextUpdate));
    }

    [SubscribeLocalEvent]
    private void OnActionToggled(Entity<ActionDrainsSatiationComponent> ent, ref ActionToggledEvent args)
    {
        if (args.Activated)
        {
            EnsureComp<ActiveActionDrainsSatiationComponent>(ent);
            ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.Delay;
            DirtyField(ent, ent.Comp, nameof(ActionDrainsSatiationComponent.NextUpdate));
        }
        else
        {
            if (HasComp<ActiveActionDrainsSatiationComponent>(ent))
                RemComp<ActiveActionDrainsSatiationComponent>(ent);
        }
    }

    public override void Update(float deltaTime)
    {
        var query = EntityQueryEnumerator<ActiveActionDrainsSatiationComponent, ActionDrainsSatiationComponent, ActionComponent>();

        while (query.MoveNext(out var uid, out _, out var drain, out var action))
        {
            if (_timing.CurTime < drain.NextUpdate)
                continue;

            drain.NextUpdate += drain.Delay;
            DirtyField(uid, drain, nameof(ActionDrainsSatiationComponent.NextUpdate));

            if (action.AttachedEntity != null && TryComp<SatiationComponent>(action.AttachedEntity, out var satiation))
            {
                // Can we remove the satiation to begin with?
                if (_satiation.GetValueOrNull((action.AttachedEntity.Value, satiation), drain.SatiationType) is
                        { } satiationAmt && satiationAmt > drain.Amount)
                {
                    // If yes, remove it!
                    _satiation.ModifyValue((action.AttachedEntity.Value, satiation), drain.SatiationType, -drain.Amount);
                }
                else if (drain.Untoggle)
                {
                    // If not and we wanna toggle the action off, do so.
                    _actions.SetToggled(uid, false);
                }
            }
        }
    }
}
