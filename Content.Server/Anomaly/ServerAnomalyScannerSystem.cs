using Content.Server.Anomaly.Components;
using Content.Server.Anomaly.Effects;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;

namespace Content.Server.Anomaly;

/// <inheritdoc cref="AnomalyScannerSystem"/>
public sealed partial class ServerAnomalyScannerSystem : AnomalyScannerSystem
{
    [Dependency] private SecretDataAnomalySystem _secretData = default!;
    [Dependency] private ServerAnomalySystem _serverAnomaly = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<AnomalyScannerComponent>(
            AnomalyScannerUiKey.Key,
            subs => subs.Event<BoundUIOpenedEvent>(OnScannerUiOpened)
        );
    }

    /// <summary> Updates device with passed anomaly data. </summary>
    public void UpdateScannerWithNewAnomaly(EntityUid scanner, EntityUid anomaly, AnomalyScannerComponent? scannerComp = null, AnomalyComponent? anomalyComp = null)
    {
        if (!Resolve(scanner, ref scannerComp) || !Resolve(anomaly, ref anomalyComp))
            return;

        scannerComp.ScannedAnomaly = anomaly;
        Appearance.SetData(scanner, AnomalyScannerVisuals.HasAnomaly, true);
        UpdateScannerData((scanner, scannerComp));
    }

    private void UpdateScannerData(Entity<AnomalyScannerComponent> ent)
    {
        var data = GetScannerData(ent.Comp);
        if (ent.Comp.Data == data)
            return;

        ent.Comp.Data = data;
        Dirty(ent);

        TryComp<AppearanceComponent>(ent, out var appearance);
        Appearance.SetData(ent, AnomalyScannerVisuals.AnomalySeverity, data?.Severity ?? 0f, appearance);
        Appearance.SetData(ent, AnomalyScannerVisuals.AnomalyStability, data?.Stability ?? AnomalyStabilityVisuals.Stable, appearance);
    }

    private void UpdateScannersOf(EntityUid anomaly)
    {
        var query = EntityQueryEnumerator<AnomalyScannerComponent>();
        while (query.MoveNext(out var uid, out var scanner))
        {
            if (scanner.ScannedAnomaly == anomaly)
                UpdateScannerData((uid, scanner));
    }
    }

    private AnomalyScannerData? GetScannerData(AnomalyScannerComponent scanner)
    {
        if (scanner.ScannedAnomaly is not { } anomaly || !TryComp<AnomalyComponent>(anomaly, out var anomalyComp))
            return null;

        return new AnomalyScannerData
        {
            Severity = Hidden(AnomalySecretData.Severity) ? null : anomalyComp.Severity,
            Stability = Hidden(AnomalySecretData.Stability) ? null : _serverAnomaly.GetStabilityVisualOrStable((anomaly, anomalyComp)),
            PointOutput = Hidden(AnomalySecretData.OutputPoint) ? null : _serverAnomaly.GetAnomalyPointValue(anomaly, anomalyComp),
            SeverityParticle = Hidden(AnomalySecretData.ParticleDanger) ? null : anomalyComp.SeverityParticleType,
            DestabilizingParticle = Hidden(AnomalySecretData.ParticleUnstable) ? null : anomalyComp.DestabilizingParticleType,
            WeakeningParticle = Hidden(AnomalySecretData.ParticleContainment) ? null : anomalyComp.WeakeningParticleType,
            TransformationParticle = Hidden(AnomalySecretData.ParticleTransformation) ? null : anomalyComp.TransformationParticleType,
            Behavior = Hidden(AnomalySecretData.Behavior) ? null : anomalyComp.CurrentBehavior,
            NextPulseTime = anomalyComp.NextPulseTime,
        };

        bool Hidden(AnomalySecretData field) => !scanner.IgnoreSecret && _secretData.IsSecret(anomaly, field);
    }

    /// <inheritdoc />
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var anomalyQuery = EntityQueryEnumerator<AnomalyComponent>();
        while (anomalyQuery.MoveNext(out var ent, out var anomaly))
        {
            var secondsUntilNextPulse = (anomaly.NextPulseTime - Timing.CurTime).TotalSeconds;
            UpdateScannerPulseTimers((ent, anomaly),  secondsUntilNextPulse);
        }
    }

    /// <inheritdoc />
    protected override void OnDoAfter(Entity<AnomalyScannerComponent> ent, ref ScannerDoAfterEvent args)
    {
        var target = args.Args.Target;
        if (args.Cancelled || args.Handled || target == null)
            return;

        base.OnDoAfter(ent, ref args);

        UpdateScannerWithNewAnomaly(ent, target.Value, ent);
    }

    private void OnScannerUiOpened(EntityUid uid, AnomalyScannerComponent component, BoundUIOpenedEvent args)
    {
        UpdateScannerData((uid, component));
    }

    [SubscribeLocalEvent]
    private void OnScannerAnomalyHealthChanged(ref AnomalyHealthChangedEvent args)
    {
        UpdateScannersOf(args.Anomaly);
    }

    [SubscribeLocalEvent]
    private void OnScannerAnomalySeverityChanged(ref AnomalySeverityChangedEvent args)
    {
        UpdateScannersOf(args.Anomaly);
    }

    [SubscribeLocalEvent]
    private void OnScannerAnomalyStabilityChanged(ref AnomalyStabilityChangedEvent args)
    {
        UpdateScannersOf(args.Anomaly);
    }

    [SubscribeLocalEvent]
    private void OnScannerAnomalyBehaviorChanged(ref AnomalyBehaviorChangedEvent args)
    {
        UpdateScannersOf(args.Anomaly);
    }

    private void UpdateScannerPulseTimers(Entity<AnomalyComponent> anomalyEnt, double secondsUntilNextPulse)
    {
        if (secondsUntilNextPulse > 5)
            return;

        var rounded = Math.Max(0, (int)Math.Ceiling(secondsUntilNextPulse));

        var scannerQuery = EntityQueryEnumerator<AnomalyScannerComponent>();
        while (scannerQuery.MoveNext(out var scannerUid, out var scanner))
        {
            if (scanner.ScannedAnomaly != anomalyEnt)
                continue;

            Appearance.SetData(scannerUid, AnomalyScannerVisuals.AnomalyNextPulse, rounded);
        }
    }
}
