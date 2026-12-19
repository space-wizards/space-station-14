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

    /// <summary> Resets pulse time, adds jittering, sends notification through comms </summary>
    [SubscribeLocalEvent]
    private void OnInit(Entity<AnomalyCriticalInstabilityComponent> ent, ref MapInitEvent args)
    {
        if(!TryComp<AnomalyComponent>(ent, out var anomalyComp))
            return;

        _anomaly.ChangeAnomalyStability(ent, ent.Comp.StabilityChangeOnInit);

        // make new timer a little more random
        var proposedNextPulse = TimeSpan.FromSeconds(ent.Comp.SetTimerAfterInitSeconds);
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
        if (!TryComp<AnomalyComponent>(ent, out var anomalyComp))
            return;

        RemComp<JitteringComponent>(ent);
        if (!HasComp<AnomalySupercriticalComponent>(ent))
        {
            Stabilize(ent, anomalyComp);
        }
    }

    /// <summary> If component is still on anomaly upon pulse - supercrit the anomaly. </summary>
    [SubscribeLocalEvent]
    private void OnAnomalyPulse(Entity<AnomalyCriticalInstabilityComponent> ent, ref AnomalyPulseEvent args)
    {
        _anomaly.StartSupercriticalEvent(ent.Owner);
    }

    /// <summary> If stabilization allowed - remove this behaviour. </summary>
    [SubscribeLocalEvent]
    private void OnStabilityChange(Entity<AnomalyCriticalInstabilityComponent> ent, ref AnomalyStabilityChangedEvent args)
    {
        if (!ent.Comp.AllowStabilization)
            return;

        // Stability is ranging from 0 to 1, where 0 is unstable and 1 is stable, so until we lower past middle - we are still in danger.
        if (!TryComp<AnomalyComponent>(args.Anomaly, out var anomalyComp) || args.Stability > 0.5)
            return;

        _anomaly.SetBehavior((ent, anomalyComp), null);
    }

    /// <summary>
    /// If stabilization is not allowed and particle stabilizes - force anomaly to instability (effectively cancelling particle effect).
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAffectedByParticle(Entity<AnomalyCriticalInstabilityComponent> ent, ref AnomalyAffectedByParticleEvent args)
    {
        if(!ent.Comp.AllowStabilization)
            return;

        if(!TryComp<AnomalyComponent>(args.Anomaly, out var anomalyComp) || ! TryComp<AnomalousParticleComponent>(args.Particle, out var particleComp))
            return;

        // force-reset to instable state, it will just hide imminent detonation severity
        if (anomalyComp.DestabilizingParticleType == particleComp.ParticleType)
        {
            // stability is clamped so it is not 'add', but actually 'set'
            _anomaly.ChangeAnomalyStability(ent, 1, anomalyComp);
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
        _anomaly.SetAnomalyStability(ent, anomalyComp, 0.5f);
        _anomaly.RefreshPulseTimer(ent, anomalyComp);
    }
}
