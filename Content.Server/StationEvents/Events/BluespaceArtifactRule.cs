using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.StationEvents.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// Handler for events spawning an artifact on station with a bluespace flash.
/// </summary>
/// <seealso cref="BluespaceArtifactRuleComponent"/>
public sealed partial class BluespaceArtifactRule : StationEventSystem<BluespaceArtifactRuleComponent>
{
    protected override void Added(Entity<BluespaceArtifactRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        if (!TryComp<StationEventComponent>(ent, out _))
            return;

        FormatBluespaceArtifactAnnouncement(ent.Owner, ent.Comp1);

        base.Added(ent, ref args);
    }

    public void FormatBluespaceArtifactAnnouncement(Entity<StationEventComponent?> stationEvent,
        BluespaceArtifactRuleComponent artifactComp)
    {
        if (!Resolve(stationEvent, ref stationEvent.Comp)
            || stationEvent.Comp.StartAnnouncement is not { } announcement)
            return;

        stationEvent.Comp.StartAnnouncement = Loc.GetString(announcement,
            ("sighting", Loc.GetString(RobustRandom.Pick(artifactComp.PossibleSightings))));
    }

    protected override void Started(Entity<BluespaceArtifactRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        var amountToSpawn = ent.Comp1.AmountToSpawn.Next(RobustRandom);
        for (var i = 0; i < amountToSpawn; i++)
        {
            if (!Station.TryFindRandomTile(out _, out _, out _, out var coords))
                return;

            Spawn(ent.Comp1.ArtifactSpawnerPrototype, coords);
            Spawn(ent.Comp1.ArtifactFlashPrototype, coords);

            Sawmill.Info($"Spawning random artifact at {coords}");
        }
    }
}
