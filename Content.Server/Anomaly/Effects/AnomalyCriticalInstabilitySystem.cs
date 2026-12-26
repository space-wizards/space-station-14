using Content.Server.Anomaly.Components;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Anomaly.Components;
using Content.Shared.Jittering;
using Content.Shared.Pinpointer;
using Content.Shared.Radio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Anomaly.Effects;

/// <summary>
/// Transforms anomaly into ticking time bomb - will supercrit on next pulse.
/// </summary>
public sealed partial class AnomalyCriticalInstabilitySystem : EntitySystem
{
    [Dependency] private ServerAnomalySystem _anomaly = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;

    [Dependency] private EntityQuery<AnomalyComponent> _anomalyQuery;
    [Dependency] private EntityQuery<AnomalousParticleComponent> _anomalyParticleQuery;

    /// <summary> Resets pulse time, adds jittering, sends notification through comms </summary>
    [SubscribeLocalEvent]
    private void OnInit(Entity<AnomalyCriticalInstabilityComponent> ent, ref MapInitEvent args)
    {
        if (!_anomalyQuery.TryComp(ent, out var anomalyComp))
            return;

        _anomaly.ChangeAnomalyStability(ent, ent.Comp.StabilityChangeOnInit);

        // make new timer a little more random
        var proposedNextPulse = TimeSpan.FromSeconds(ent.Comp.SetNextPulseTo);
        var actualTimeUntilBoom = _anomaly.RefreshPulseTimer(ent, anomalyComp, proposedNextPulse);
        DebugTools.Assert(actualTimeUntilBoom.HasValue);
        _jitter.DoJitter(ent, actualTimeUntilBoom.Value, true);

        var channel = ent.Comp.AnnouncementChannel;
        var announcementLoc = ent.Comp.AnnouncementText;
        if (channel == null || announcementLoc == null)
            return;

        SendNotification(ent, announcementLoc.Value, channel.Value);
    }

    /// <summary>
    /// If new behaviour does not have <see cref="AnomalyCriticalInstabilityComponent"/> - removes it from anomaly and stabilizes it.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnShutdown(Entity<AnomalyCriticalInstabilityComponent> ent, ref ComponentShutdown args)
    {
        if (!_anomalyQuery.TryComp(ent, out var anomalyComp))
            return;

        RemComp<JitteringComponent>(ent);

        if (!HasComp<AnomalySupercriticalComponent>(ent))
            Stabilize(ent, anomalyComp);
    }

    /// <summary> If component is still on anomaly upon pulse - supercrit the anomaly. </summary>
    [SubscribeLocalEvent]
    private void OnAnomalyPulse(Entity<AnomalyCriticalInstabilityComponent> ent, ref AnomalyPulseEvent args)
    {
        _anomaly.StartSupercriticalEvent(ent.Owner);
    }

    /// <summary> If stabilized - remove behaviour. </summary>
    [SubscribeLocalEvent]
    private void OnStabilityChange(Entity<AnomalyCriticalInstabilityComponent> ent, ref AnomalyStabilityChangedEvent args)
    {
        // if we already marked as removed - do nothing
        if (ent.Comp.LifeStage != ComponentLifeStage.Running)
            return;

        // Stability is ranging from 0 to 1, where 0 is unstable and 1 is stable, so until we lower past middle - we are still in danger.
        if (!_anomalyQuery.TryComp(args.Anomaly, out var anomalyComp) || args.Stability > anomalyComp.GrowthThreshold)
            return;

        _anomaly.SetRandomBehaviour((ent, anomalyComp));
    }

    /// <summary> If particle transforms - increment transformation possibility. </summary>
    [SubscribeLocalEvent]
    private void OnBeforeAffectedByParticle(Entity<AnomalyCriticalInstabilityComponent> ent, ref BeforeAnomalyParticleAffectEvent args)
    {
        if (!_anomalyParticleQuery.TryComp(args.Particle, out var particle)
            || !_anomalyQuery.TryComp(args.Anomaly, out var anomaly))
        {
            return;
        }

        if (_anomaly.IsTransformationParticle((ent, anomaly), particle))
        {
            ent.Comp.CurrentTransformationHits++;
            if (anomaly.Continuity < 1f)
            {
                var additionalContinuityPerHit
                    = (1f - anomaly.InitialContinuity) / ent.Comp.HitsRequiredToGuaranteedTransformation;
                var newValue = anomaly.InitialContinuity + additionalContinuityPerHit * ent.Comp.CurrentTransformationHits;
                _anomaly.SetContinuity(ent, anomaly, newValue);
            }
        }
    }

    private void SendNotification(Entity<AnomalyCriticalInstabilityComponent> ent, LocId announcementLoc, ProtoId<RadioChannelPrototype> channel)
    {
        var location = FormattedMessage.RemoveMarkupPermissive(
            _navMap.GetNearestBeaconString((ent, Transform(ent)))
        );

        var message = Loc.GetString(announcementLoc, ("location", location));

        var generators = EntityQueryEnumerator<AnomalyGeneratorComponent>();
        while (generators.MoveNext(out var uid, out _))
        {
            if (Transform(uid).MapID == Transform(ent).MapID)
            {
                _radio.SendRadioMessage(ent.Owner, message, channel, ent.Owner, escapeMarkup: false);
                break;
            }
        }
    }

    private void Stabilize(Entity<AnomalyCriticalInstabilityComponent> ent, AnomalyComponent anomalyComp)
    {
        // force stability drop. If it was due to ONLY behaviour change - we will force it from max(1) to stable(0.5)
        // and if it was due to particle - we will force it down to 0, which is bad but oh well...
        _anomaly.SetAnomalyStability(ent, anomalyComp, anomalyComp.GrowthThreshold);
        _anomaly.RefreshPulseTimer(ent, anomalyComp);
        _anomaly.ResetContinuity(ent, anomalyComp);
    }
}
