using Content.Server.Anomaly.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Research.Components;

namespace Content.Server.Anomaly;

/// <summary>
/// This handles anomalous vessel as well as
/// the calculations for how many points they
/// should produce.
/// </summary>
public sealed partial class ServerAnomalySystem
{
    [SubscribeLocalEvent]
    private void OnExamined(Entity<AnomalyVesselComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushText(ent.Comp.Anomaly == null
            ? Loc.GetString("anomaly-vessel-component-not-assigned")
            : Loc.GetString("anomaly-vessel-component-assigned"));
    }

    [SubscribeLocalEvent]
    private void OnVesselShutdown(Entity<AnomalyVesselComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Anomaly is not { } anomaly)
            return;

        if (!TryComp<AnomalyComponent>(anomaly, out var anomalyComp))
            return;

        anomalyComp.ConnectedVessel = null;
    }

    [SubscribeLocalEvent]
    private void OnVesselMapInit(Entity<AnomalyVesselComponent> ent, ref MapInitEvent args)
    {
        UpdateVesselAppearance(ent, ent);
    }

    [SubscribeLocalEvent]
    private void OnVesselInteractUsing(Entity<AnomalyVesselComponent> ent, ref InteractUsingEvent args)
    {
        if (ent.Comp.Anomaly != null ||
            !TryComp<AnomalyScannerComponent>(args.Used, out var scanner) ||
            scanner.ScannedAnomaly is not { } anomaly)
        {
            return;
        }

        if (!TryComp<AnomalyComponent>(anomaly, out var anomalyComponent) || anomalyComponent.ConnectedVessel != null)
            return;

        if (Transform(anomaly).GridUid != Transform(ent).GridUid)
            return;

        ent.Comp.Anomaly = scanner.ScannedAnomaly;
        anomalyComponent.ConnectedVessel = ent;
        _radiation.SetSourceEnabled(ent.Owner, true);
        UpdateVesselAppearance(ent, ent);
        Popup.PopupEntity(Loc.GetString("anomaly-vessel-component-anomaly-assigned"), ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnVesselGetPointsPerSecond(Entity<AnomalyVesselComponent> ent, ref ResearchServerGetPointsPerSecondEvent args)
    {
        if (!this.IsPowered(ent, EntityManager) ||
            ent.Comp.Anomaly is not {} anomaly ||
            Transform(anomaly).GridUid != Transform(ent).GridUid)
            return;

        args.Points += (int) (GetAnomalyPointValue(anomaly) * ent.Comp.PointMultiplier);
    }

    [SubscribeLocalEvent]
    private void OnVesselAnomalyShutdown(ref AnomalyShutdownEvent args)
    {
        var query = EntityQueryEnumerator<AnomalyVesselComponent>();
        while (query.MoveNext(out var ent, out var component))
        {
            if (args.Anomaly != component.Anomaly)
                continue;

            component.Anomaly = null;
            UpdateVesselAppearance(ent,  component);
            _radiation.SetSourceEnabled(ent, false);

            if (!args.Supercritical)
                continue;
            _explosion.TriggerExplosive(ent);
        }
    }

    [SubscribeLocalEvent]
    private void OnVesselAnomalyStabilityChanged(ref AnomalyStabilityChangedEvent args)
    {
        var query = EntityQueryEnumerator<AnomalyVesselComponent>();
        while (query.MoveNext(out var ent, out var component))
        {
            if (args.Anomaly != component.Anomaly)
                continue;

            UpdateVesselAppearance(ent,  component);
        }
    }

    /// <summary>
    /// Updates the appearance of an anomaly vessel
    /// based on whether or not it has an anomaly
    /// </summary>
    /// <param name="uid"></param>
    /// <param name="component"></param>
    public void UpdateVesselAppearance(EntityUid uid, AnomalyVesselComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        var on = component.Anomaly != null;

        if (!TryComp<AppearanceComponent>(uid, out var appearanceComponent))
            return;

        Appearance.SetData(uid, AnomalyVesselVisuals.HasAnomaly, on, appearanceComponent);
        if (_pointLight.TryGetLight(uid, out var pointLightComponent))
            _pointLight.SetEnabled(uid, on, pointLightComponent);

        if (component.Anomaly == null || !TryGetStabilityVisual(component.Anomaly.Value, out var visual))
            visual = AnomalyStabilityVisuals.Stable;

        Appearance.SetData(uid, AnomalyVesselVisuals.AnomalySeverity, visual, appearanceComponent);

        _ambient.SetAmbience(uid, on);
    }

    private void UpdateVessels()
    {
        var query = EntityQueryEnumerator<AnomalyVesselComponent>();
        while (query.MoveNext(out var vesselEnt, out var vessel))
        {
            if (vessel.Anomaly is not { } anomUid)
                continue;

            if (!TryComp<AnomalyComponent>(anomUid, out var anomaly))
                continue;

            if (Timing.CurTime < vessel.NextBeep)
                continue;

            // a lerp between the max and min values for each threshold.
            // longer beeps that get shorter as the anomaly gets more extreme
            float timerPercentage;
            if (anomaly.Stability <= anomaly.DecayThreshold)
                timerPercentage = (anomaly.DecayThreshold - anomaly.Stability) / anomaly.DecayThreshold;
            else if (anomaly.Stability >= anomaly.GrowthThreshold)
                timerPercentage = (anomaly.Stability - anomaly.GrowthThreshold) / (1 - anomaly.GrowthThreshold);
            else //it's not unstable
                continue;

            Audio.PlayPvs(vessel.BeepSound, vesselEnt);
            var beepInterval = (vessel.MaxBeepInterval - vessel.MinBeepInterval) * (1 - timerPercentage) + vessel.MinBeepInterval;
            vessel.NextBeep = beepInterval + Timing.CurTime;
        }
    }
}
