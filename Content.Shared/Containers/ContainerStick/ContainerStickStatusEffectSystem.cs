using Content.Shared.Hands;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Containers;

namespace Content.Shared.Containers.ContainerStick;

/// <summary>
/// Manager for <see cref="ContainerStickStatusEffectComponent"/>.
/// </summary>
public sealed partial class ContainerStickStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnGotInserted(Entity<ContainerStickStatusEffectComponent> status, ref StatusEffectRelayedEvent<GotEquippedHandEvent> args)
    {
        var attemptEv = new GluedEffectAttemptEvent();
        RaiseLocalEvent(args.Args.User, ref attemptEv);

        if (attemptEv.Cancelled)
            return; // Entity is immune to stickiness

        var comp = EnsureComp<UnremoveableStatusEffectComponent>(status);
        comp.DeleteOnDrop = false;

        _popup.PopupEntity(
            Loc.GetString(status.Comp.StuckPopup, ("entity", args.AppliedTo), ("container", args.Args.User)),
            args.AppliedTo);
    }

    [SubscribeLocalEvent]
    private void OnGluedEffectAttemptEvent(Entity<ContainerStickImmuneComponent> entity, ref GluedEffectAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnGluedEffectAttemptEvent(Entity<ContainerStickImmuneComponent> entity, ref InventoryRelayedEvent<GluedEffectAttemptEvent> args)
    {
        OnGluedEffectAttemptEvent(entity, ref args.Args);
    }
}
