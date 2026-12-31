using System.Linq;
using Content.Server.StationEvents.Components;
using Content.Server.VentHorde.Systems;
using Content.Shared.GameTicking.Components;
using Content.Shared.StationEvents.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// Mimics another event with a false announcement.
/// </summary>
public sealed partial class FalseAlarmRule : StationEventSystem<FalseAlarmRuleComponent>
{
    [Dependency] private EventManagerSystem _event = default!;
    [Dependency] private VentHordeSystem _horde = default!;
    [Dependency] private GreytideVirusRule _greytide = default!;
    [Dependency] private BreakerFlipRule _breakerFlip = default!;
    [Dependency] private BluespaceArtifactRule _bluespaceArtifact = default!;
    [Dependency] private AnomalySpawnRule _anomalySpawn = default!;
    [Dependency] private CargoGiftsRule _cargoGifts = default!;
    [Dependency] private IComponentFactory _componentFactory = default!;

    protected override void Added(Entity<FalseAlarmRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        var candidates = _event.AllEvents().Where(p => p.Value.StartAnnouncement is not null);
        if (ent.Comp1.Whitelist.Count > 0)
            candidates = candidates.Where(p => ent.Comp1.Whitelist.Contains(p.Key.ID));

        var candidatesList = candidates.ToList();

        // Don't pick vent horde if no vents.
        EntityUid? vent = null;
        if (candidatesList.Any(p => p.Key.HasComp<VentHordeRuleComponent>(_componentFactory)))
        {
            vent = _horde.ChooseVent();
            if (vent is null)
                candidatesList.RemoveAll(p => p.Key.HasComp<VentHordeRuleComponent>(_componentFactory));
        }

        if (!TryComp<StationEventComponent>(ent, out var stationEvent))
        {
            base.Added(ent, ref args);
            return;
        }

        if (candidatesList.Count <= 0)
        {
            stationEvent.EndAnnouncement = null;
            stationEvent.Duration = TimeSpan.FromSeconds(1);
            base.Added(ent, ref args);
            return;
        }

        var (prototype, source) = RobustRandom.Pick(candidatesList);

        stationEvent.StartAnnouncement = source.StartAnnouncement;
        stationEvent.StartAudio = source.StartAudio;
        stationEvent.StartAnnouncementColor = source.StartAnnouncementColor;

        // Event-specific announcement work.

        if (prototype.HasComp<VentHordeRuleComponent>(_componentFactory) && vent is { } chosenVent)
            _horde.FormatHordeAnnouncement(chosenVent, ent.Owner);

        if (prototype.TryComp<GreytideVirusRuleComponent>(out var virusComp, _componentFactory))
            _greytide.FormatVirusAnnouncement(ent.Owner, virusComp);

        if (prototype.HasComp<BreakerFlipRuleComponent>(_componentFactory))
            _breakerFlip.FormatBreakerFlipAnnouncement(ent.Owner);

        if (prototype.TryComp<BluespaceArtifactRuleComponent>(out var artifactComp, _componentFactory))
            _bluespaceArtifact.FormatBluespaceArtifactAnnouncement(ent.Owner, artifactComp);

        if (prototype.HasComp<AnomalySpawnRuleComponent>(_componentFactory))
            _anomalySpawn.FormatAnomalySpawnAnnouncement(ent.Owner);

        if (prototype.TryComp<CargoGiftsRuleComponent>(out var giftsComp, _componentFactory))
            _cargoGifts.FormatCargoGiftsAnnouncement(ent.Owner, giftsComp);

        base.Added(ent, ref args);
    }
}
