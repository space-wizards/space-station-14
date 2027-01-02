using System.Linq;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.StationEvents.Components;
using Content.Shared.APC;
using Content.Shared.Database;
using Content.Shared.GameTicking.Components;
using Content.Shared.StationEvents.Components;
using Content.Shared.StationEvents.Events;
using JetBrains.Annotations;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// Handler for events that turn off a handful of APCs on a station.
/// </summary>
/// <seealso cref="BreakerFlipRuleComponent"/>
[UsedImplicitly]
public sealed partial class BreakerFlipRule : StationEventSystem<BreakerFlipRuleComponent>
{
    [Dependency] private ApcSystem _apcSystem = default!;

    protected override void Added(Entity<BreakerFlipRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        if (!TryComp<StationEventComponent>(ent, out _))
            return;

        FormatBreakerFlipAnnouncement(ent.Owner);

        base.Added(ent, ref args);
    }

    public void FormatBreakerFlipAnnouncement(Entity<StationEventComponent?> stationEvent)
    {
        if (!Resolve(stationEvent, ref stationEvent.Comp)
            || stationEvent.Comp.StartAnnouncement is not { } announcement)
            return;

        stationEvent.Comp.StartAnnouncement = Loc.GetString(announcement,
            ("data", Loc.GetString($"random-sentience-event-data-{RobustRandom.Next(1, 6)}")));
    }

    protected override void Started(Entity<BreakerFlipRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        var stationApcs = Station.GetEntitiesWithComponentOnStation<ApcComponent>(true).ToList();

        var toDisable = Math.Min(ent.Comp1.AffectedQuantity.Next(RobustRandom), stationApcs.Count);
        if (toDisable == 0)
            return;

        RobustRandom.Shuffle(stationApcs);

        for (var i = 0; i < toDisable; i++)
        {
            var apc = stationApcs[i];
            _apcSystem.ApcToggleBreaker(apc.AsNullable());

            var stateString = apc.Comp.MainBreakerEnabled ? "Enabled" : "Disabled";
            AdminLogManager.Add(LogType.ItemConfigure,
                LogImpact.Medium,
                $"Station event {ToPrettyString(ent):user} set the main breaker state of {ToPrettyString(apc):entity} to {stateString:state}");
        }
    }
}
