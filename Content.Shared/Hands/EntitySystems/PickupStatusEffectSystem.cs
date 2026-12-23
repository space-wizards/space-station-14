using Content.Shared.Charges.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Throwing;
using Robust.Shared.Network;
using Robust.Shared.Random;

namespace Content.Shared.Hands.EntitySystems;

/// <summary>
/// Manages event subscriptions for status effects which apply on an item moving to the hands.
/// </summary>
public sealed partial class PickupStatusEffectSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    #region Slip

    [SubscribeLocalEvent]
    private void OnGettingInsertedAttempt(Entity<PickupSlipStatusEffectComponent> status, ref StatusEffectRelayedEvent<BeforeGettingEquippedHandEvent> args)
    {
        var attemptEv = new LubedEffectAttemptEvent();
        RaiseLocalEvent(args.Args.User, ref attemptEv);

        if (attemptEv.Cancelled)
            return; // Entity is immune to slippery, pick up as normal

        args.Args = args.Args with { Cancelled = true };

        // If the lube is limited, decrement it and delete it if it's out
        if (TryComp<LimitedChargesComponent>(status.Owner, out var chargeComp))
        {
            _charges.TryUseCharge((status.Owner, chargeComp));
            if (_charges.IsEmpty((status.Owner, chargeComp)))
                QueueDel(status);
        }

        // Throwing isn't predicted so we don't want to predict setting coordinates, or it will look weird.
        if (_net.IsClient)
            return;

        _transform.SetCoordinates(args.AppliedTo, Transform(args.Args.User).Coordinates);
        _throwing.TryThrow(args.AppliedTo, _random.NextVector2(), status.Comp.SlipStrength, args.Args.User);

        _popup.PopupEntity(
            Loc.GetString(status.Comp.SlippedPopup, ("entity", args.AppliedTo), ("container", args.Args.User)),
            args.AppliedTo);
    }

    [SubscribeLocalEvent]
    private void OnLubedEffectAttemptEvent(Entity<PickupSlipImmuneComponent> entity, ref LubedEffectAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnLubedEffectAttemptEvent(Entity<PickupSlipImmuneComponent> entity, ref InventoryRelayedEvent<LubedEffectAttemptEvent> args)
    {
        OnLubedEffectAttemptEvent(entity, ref args.Args);
    }

    #endregion
    #region Stick

    [SubscribeLocalEvent]
    private void OnGotInserted(Entity<PickupStickStatusEffectComponent> status, ref StatusEffectRelayedEvent<GotEquippedHandEvent> args)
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
    private void OnGluedEffectAttemptEvent(Entity<PickupStickImmuneComponent> entity, ref GluedEffectAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnGluedEffectAttemptEvent(Entity<PickupStickImmuneComponent> entity, ref InventoryRelayedEvent<GluedEffectAttemptEvent> args)
    {
        OnGluedEffectAttemptEvent(entity, ref args.Args);
    }

    #endregion
}
