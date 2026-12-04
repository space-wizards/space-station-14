using Content.Shared.Anomaly.Components;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;

namespace Content.Shared.Anomaly;

public abstract partial class SharedAnomalySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;

    private void InitializeSabotage()
    {
        SubscribeLocalEvent<AnomalySabotageComponent, AfterInteractEvent>(OnSabotageAfterInteract);
        SubscribeLocalEvent<AnomalySabotageComponent, AnomalySabotageDoAfterEvent>(OnSabotageDoAfter);
        SubscribeLocalEvent<AnomalySabotagedComponent, ExaminedEvent>(OnSabotagedExamined);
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
        if (args.Cancelled || args.Handled || EntityManager.IsQueuedForDeletion(ent) ||
            args.Args.Target is not { } target || EntityManager.IsQueuedForDeletion(target) ||
            !TryComp<AnomalyComponent>(target, out var anomaly) || HasComp<AnomalySabotagedComponent>(target))
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        AddComp<AnomalySabotagedComponent>(target);
        // Refresh already linked scanners and vessels
        ChangeAnomalyStability(target, 0, anomaly);
        SetScannerSupercritical((target, anomaly), false);
        AdminLog.Add(LogType.Anomaly, LogImpact.High,
            $"{ToPrettyString(args.User):player} attached {ToPrettyString(ent)} to anomaly {ToPrettyString(target)}.");
        Popup.PopupEntity(Loc.GetString("anomaly-sabotage-attached"), target, args.User);
        QueueDel(ent);
    }

    private void OnSabotagedExamined(Entity<AnomalySabotagedComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("anomaly-sabotage-examine"));
    }

    private void ApplySabotagePulse(Entity<AnomalyComponent> anomaly)
    {
        if (!HasComp<AnomalySabotagedComponent>(anomaly))
            return;

        ChangeAnomalyStability(anomaly, 0.2f, anomaly.Comp);
    }
}
