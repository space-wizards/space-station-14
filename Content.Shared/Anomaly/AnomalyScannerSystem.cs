using Content.Shared.Anomaly.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.Anomaly;

/// <summary> System for controlling anomaly scanner device. </summary>
public abstract partial class AnomalyScannerSystem : EntitySystem
{
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected SharedAppearanceSystem Appearance = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] protected SharedUserInterfaceSystem UI = default!;

    [SubscribeLocalEvent]
    private void OnScannerAnomalyShutdown(ref AnomalyShutdownEvent args)
    {
        var query = EntityQueryEnumerator<AnomalyScannerComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            if (component.ScannedAnomaly != args.Anomaly)
                continue;

            // Anomaly over, reset all the data
            component.ScannedAnomaly = null;
            component.Data = null;
            Dirty(uid, component);

            Appearance.SetData(uid, AnomalyScannerVisuals.HasAnomaly, false);
            Appearance.SetData(uid, AnomalyScannerVisuals.AnomalyIsSupercritical, false);
            Appearance.SetData(uid, AnomalyScannerVisuals.AnomalyNextPulse, 0);
            Appearance.SetData(uid, AnomalyScannerVisuals.AnomalySeverity, 0);
            Appearance.SetData(uid, AnomalyScannerVisuals.AnomalyStability, AnomalyStabilityVisuals.Stable);
        }
    }

    [SubscribeLocalEvent]
    private void OnScannerAfterInteract(Entity<AnomalyScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Target is not { } target)
            return;

        if (!HasComp<AnomalyComponent>(target))
            return;

        if (!args.CanReach)
            return;

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            args.User,
            ent.Comp.ScanDoAfterDuration,
            new ScannerDoAfterEvent(),
            ent,
            target: target,
            used: ent
        )
        {
            DistanceThreshold = 2f,
            ExamineText = Loc.GetString(ent.Comp.DoAfterExamineText, ("user", args.User)),
        };
        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    [SubscribeLocalEvent]
    protected virtual void OnDoAfter(Entity<AnomalyScannerComponent> ent, ref ScannerDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Args.Target == null)
            return;

        Audio.PlayPredicted(ent.Comp.CompleteSound, ent, args.User);
        Popup.PopupEntity(Loc.GetString("anomaly-scanner-component-scan-complete"), ent, args.User);

        UI.OpenUi(ent.Owner, AnomalyScannerUiKey.Key, args.User);

        args.Handled = true;
    }

}
