using Content.Server.Nuke;
using Content.Server.RoundEnd;
using Content.Server.Station.Systems;
using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Nuke;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Random;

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

        var nukes = _stationSystem.GetEntitiesWithComponentOnStation<NukeComponent>(false, out var station);
        if (station == null)
        {
            ForceEndSelf((rule.Owner, rule.Comp2));
            return;
        }

        nukes.RemoveWhere(nuke => nuke.Comp.OriginStation != station.Value.Owner ||
            nuke.Comp.Status is NukeStatus.ARMED or NukeStatus.COOLDOWN);
        if (nukes.Count == 0)
        {
            ForceEndSelf((rule.Owner, rule.Comp2));
            return;
        }

        var picked = RobustRandom.Pick(nukes);
        rule.Comp1.PickedNuke = picked.Owner;

        // If nuke was already armed by other causes and then disarmed,
        // start counter from beginning again to give leeway.
        _nukeSystem.SetRemainingTime(picked.Owner, picked.Comp.Timer, picked.Comp);
        _nukeSystem.ArmBomb(picked.Owner, picked.Comp);
    }

    [SubscribeLocalEvent]
    private void OnNukeExploded(NukeExplodedEvent ev)
    {
        EndRuleForNuke(ev.ExplodedNuke, true);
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

    private void EndRuleForNuke(EntityUid nuke, bool detonated = false)
    {
        var matched = false;
        var query = QueryActiveRules();
        while (query.MoveNext(out var uid, out var component, out _, out var gameRule))
        {
            if (component.PickedNuke != nuke)
                continue;

            component.Detonated = detonated;
            matched = true;
            ForceEndSelf((uid, gameRule));
        }

        if (matched && detonated)
            _roundEndSystem.EndRound();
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
