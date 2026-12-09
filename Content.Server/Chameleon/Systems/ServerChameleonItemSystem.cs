using Content.Server.Cargo.Components;
using Content.Shared.Chameleon.Components;
using Content.Shared.Chameleon.Systems;
using Content.Shared.Emp;
using Content.Shared.Paper;
using Robust.Shared.Prototypes;


namespace Content.Server.Chameleon.Systems;

public sealed partial class ServerChameleonItemSystem : SharedChameleonItemSystem
{
    [Dependency] private PaperSystem _paperSystem = default!;

    public override void Initialize()
    {
        base.Initialize();
    }

    [SubscribeLocalEvent]
    private void OnOrdered(Entity<ChameleonItemComponent> ent, ref FulfilledCargoOrderEvent args)
    {
        if (string.IsNullOrEmpty(ent.Comp.CopyTarget)
            || !ProtoMan.Resolve(ent.Comp.CopyTarget, out EntityPrototype? proto)
            || proto == null)
        {
            return;
        }

        if (!TryComp(args.Label, out PaperComponent? paper))
            return;

        _paperSystem.SetContent(
            (args.Label, paper),
            Loc.GetString(
                "cargo-console-paper-print-text",
                ("orderNumber", args.Order.OrderId), //if ordering multiple the order id will be the same, call it a tell.
                ("itemName", proto.Name), //replace the name on the label with what was ordered so it looks more legit
                ("orderQuantity", 1), //when spawning multiple, each will have a different disguise so just say we ordered one.
                ("requester", args.Order.Requester),
                (
                    "reason",
                    string.IsNullOrWhiteSpace(args.Order.Reason)
                        ? Loc.GetString("cargo-console-paper-reason-default")
                        : args.Order.Reason
                ),
                ("account", Loc.GetString(args.Account.Name)),
                ("accountcode", Loc.GetString(args.Account.Code)),
                (
                    "approver",
                    string.IsNullOrWhiteSpace(args.Order.Approver)
                        ? Loc.GetString("cargo-console-paper-approver-default")
                        : args.Order.Approver
                )
            )
        );
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        // Randomize EMP-affected clothing
        var query = EntityQueryEnumerator<EmpDisabledComponent, ChameleonItemComponent, ChameleonItemEMPComponent>();
        while (query.MoveNext(out var uid, out _, out var chameleon, out var chameleonEMP))
        {
            if (!chameleonEMP.EmpContinuous)
                continue;

            if (Timing.CurTime < chameleonEMP.NextEmpChange)
                continue;

            // randomly pick cloth element from available and apply it
            var pick = GetRandomValidPrototype(chameleon.Slot, chameleon.Whitelist);
            SetSelectedPrototype((uid, chameleon), pick);

            chameleonEMP.NextEmpChange += TimeSpan.FromSeconds(1f / chameleonEMP.EmpChangeIntensity);
        }
    }

}
