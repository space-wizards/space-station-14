using Content.Server.Nuke;
using Content.Server.RoundEnd;
using Content.Server.Station.Systems;
using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Nuke;
using Content.Shared.StationEvents.Events;

namespace Content.Server.StationEvents.Events;

public sealed partial class SuddenNukeArmRule : StationEventSystem<SuddenNukeArmRuleComponent>
{
    [Dependency] private NukeSystem _nukeSystem = default!;
    [Dependency] private RoundEndSystem _roundEndSystem = default!;
    [Dependency] private ServerStationSystem _stationSystem = default!;

    protected override void Started(Entity<SuddenNukeArmRuleComponent, GameRuleComponent> rule,
        ref GameRuleStartedEvent args)
    {
        base.Started(rule, ref args);

        var nukes = _stationSystem.GetEntitiesWithComponentOnStation<NukeComponent>(false);

        foreach (var nuke in nukes)
        {
            if (nuke.Comp.Status == NukeStatus.ARMED)
                continue;

            // If nuke was already armed by other causes and then disarmed,
            // start counter from beginning again to give leeway.
            _nukeSystem.SetRemainingTime(nuke.Owner, nuke.Comp.Timer, nuke.Comp);

            _nukeSystem.ArmBomb(nuke.Owner, nuke.Comp);

            rule.Comp1.PickedNuke = nuke.Owner;
            return;
        }
    }

    protected override void ActiveTick(EntityUid uid, SuddenNukeArmRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        if (component.PickedNuke is null)
            ForceEndSelf((uid, gameRule));
    }

    [SubscribeLocalEvent]
    private void OnNukeExploded(NukeExplodedEvent ev)
    {
        var detonated = false;

        var query = QueryAllRules();
        while (query.MoveNext(out var uid, out var component, out var gameRule))
        {
            if (component.PickedNuke != ev.ExplodedNuke)
                continue;

            component.Detonated = true;
            component.PickedNuke = null;
            detonated = true;

            ForceEndSelf((uid, gameRule));
        }

        if (detonated)
            _roundEndSystem.EndRound();
    }

    [SubscribeLocalEvent]
    private void OnNukeDisarm(NukeDisarmSuccessEvent ev)
    {
        EndRuleForNuke(ev.DisarmedNuke);
    }

    [SubscribeLocalEvent]
    private void OnNukeRemoved(NukeRemovedEvent ev)
    {
        EndRuleForNuke(ev.RemovedNuke);
    }

    private void EndRuleForNuke(EntityUid nuke)
    {
        var query = QueryAllRules();
        while (query.MoveNext(out var uid, out var component, out var gameRule))
        {
            if (component.PickedNuke != nuke)
                continue;

            component.PickedNuke = null;
            ForceEndSelf((uid, gameRule));
        }
    }

    protected override void AppendRoundEndText(Entity<SuddenNukeArmRuleComponent> rule,
        ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(rule, ref args);

        if (!rule.Comp.Detonated)
            return;

        args.AddLine(Loc.GetString("sudden-nuke-arm-event-end-round-nuke-exploded"));
        args.AddLine("");
    }
}
