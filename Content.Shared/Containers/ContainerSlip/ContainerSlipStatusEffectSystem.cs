using Content.Shared.Hands;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Throwing;
using Robust.Shared.Network;
using Robust.Shared.Random;

namespace Content.Shared.Containers.ContainerSlip;

/// <summary>
/// Manager for <see cref="ContainerSlipStatusEffectComponent"/>.
/// </summary>
public sealed partial class ContainerSlipStatusEffectSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    [SubscribeLocalEvent]
    private void OnGettingInsertedAttempt(Entity<ContainerSlipStatusEffectComponent> status, ref StatusEffectRelayedEvent<BeforeGettingEquippedHandEvent> args)
    {
        var attemptEv = new LubedEffectAttemptEvent();
        RaiseLocalEvent(args.Args.User, ref attemptEv);

        if (attemptEv.Cancelled)
            return; // Entity is immune to slippery, pick up as normal

        args.Args = args.Args with { Cancelled = true };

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
    private void OnLubedEffectAttemptEvent(Entity<ContainerSlipImmuneComponent> entity, ref LubedEffectAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnLubedEffectAttemptEvent(Entity<ContainerSlipImmuneComponent> entity, ref InventoryRelayedEvent<LubedEffectAttemptEvent> args)
    {
        OnLubedEffectAttemptEvent(entity, ref args.Args);
    }
}
