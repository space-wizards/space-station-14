using Content.Shared.Anomaly.Components;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Tools.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Anomaly;

public abstract partial class SharedAnomalySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedToolSystem _tools = default!;

    private static readonly EntProtoId SabotagePrototype = "AnomalySabotage";

    private void InitializeSabotage()
    {
        SubscribeLocalEvent<AnomalySabotageComponent, AfterInteractEvent>(OnSabotageAfterInteract);
        SubscribeLocalEvent<AnomalySabotageComponent, AnomalySabotageDoAfterEvent>(OnSabotageDoAfter);
        SubscribeLocalEvent<AnomalySabotagedComponent, ExaminedEvent>(OnSabotagedExamined);
        SubscribeLocalEvent<AnomalySabotagedComponent, InteractUsingEvent>(OnSabotagedInteractUsing);
        SubscribeLocalEvent<AnomalySabotagedComponent, AnomalySabotageRemoveDoAfterEvent>(OnSabotageRemoveDoAfter);
    }

    private void OnSabotageAfterInteract(Entity<AnomalySabotageComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<AnomalyComponent>(target))
            return;

        args.Handled = true;
        if (HasComp<AnomalySabotagedComponent>(target))
        {
            Popup.PopupEntity(Loc.GetString("anomaly-sabotage-already-attached"), target, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.AttachDelay,
            new AnomalySabotageDoAfterEvent(), ent, target: target, used: ent)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameTool,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnSabotageDoAfter(Entity<AnomalySabotageComponent> ent, ref AnomalySabotageDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled ||
            args.Args.Target is not { } target ||
            !TryComp<AnomalyComponent>(target, out var anomaly) ||
            HasComp<AnomalySabotagedComponent>(target))
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        var sabotage = AddComp<AnomalySabotagedComponent>(target);
        sabotage.InstabilityPerPulse = ent.Comp.InstabilityPerPulse;
        Dirty(target, sabotage);
        // Refresh already linked scanners and vessels
        ChangeAnomalyStability(target, 0, anomaly);
        SetScannerSupercritical((target, anomaly), false);
        AdminLog.Add(LogType.Anomaly, LogImpact.Medium,
            $"{ToPrettyString(args.User):player} attached {ToPrettyString(ent)} to anomaly {ToPrettyString(target)}.");
        Popup.PopupEntity(Loc.GetString("anomaly-sabotage-attached"), target, args.User);
        QueueDel(ent);
    }

    private void OnSabotagedExamined(Entity<AnomalySabotagedComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange && ent.Comp.Revealed)
            args.PushMarkup(Loc.GetString("anomaly-sabotage-examine"));
    }

    private void OnSabotagedInteractUsing(Entity<AnomalySabotagedComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !ent.Comp.Revealed)
            return;

        args.Handled = _tools.UseTool(args.Used, args.User, ent, 2f, SharedToolSystem.CutQuality,
            new AnomalySabotageRemoveDoAfterEvent());
    }

    private void OnSabotageRemoveDoAfter(Entity<AnomalySabotagedComponent> ent, ref AnomalySabotageRemoveDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !ent.Comp.Revealed ||
            !TryComp<AnomalyComponent>(ent, out var anomaly))
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        RemComp<AnomalySabotagedComponent>(ent);
        SpawnNextToOrDrop(SabotagePrototype, ent);
        ChangeAnomalyStability(ent, 0, anomaly);
        SetScannerSupercritical((ent, anomaly), HasComp<AnomalySupercriticalComponent>(ent));
        AdminLog.Add(LogType.Anomaly, LogImpact.Low,
            $"{ToPrettyString(args.User):player} removed an anomaly bug from {ToPrettyString(ent)}.");
        Popup.PopupEntity(Loc.GetString("anomaly-sabotage-removed"), ent, args.User);
    }

    private void ApplySabotagePulse(Entity<AnomalyComponent> anomaly)
    {
        if (!TryComp<AnomalySabotagedComponent>(anomaly, out var sabotage))
            return;

        ChangeAnomalyStability(anomaly, sabotage.InstabilityPerPulse, anomaly.Comp);
    }
}

[Serializable, NetSerializable]
public sealed partial class AnomalySabotageDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class AnomalySabotageRemoveDoAfterEvent : SimpleDoAfterEvent;
