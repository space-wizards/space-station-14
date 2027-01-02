using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// Starts a configurable number of random events from configured pools.
/// </summary>
public sealed partial class MultipleStationEventsRule : StationEventSystem<MultipleStationEventsRuleComponent>
{
    [Dependency] private EventManagerSystem _event = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Started(Entity<MultipleStationEventsRuleComponent, GameRuleComponent> ent,
        ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        var count = _random.Next(ent.Comp1.MinimumEvents, ent.Comp1.MaximumEvents + 1);
        _event.RunRandomEvents(ent.Comp1.Tables, count, ent.Comp1.PickWithReplacement);
    }
}
