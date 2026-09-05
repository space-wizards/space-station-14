using Content.Shared.Inventory;
using Content.Shared.StatusEffectNew;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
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
    [Dependency] private ThrowingSystem _throwing = default!;

    [SubscribeLocalEvent]
    private void OnGettingInsertedAttempt(Entity<ContainerSlipStatusEffectComponent> status, ref StatusEffectRelayedEvent<ContainerGettingInsertedAttemptEvent> args)
    {
        if (TryPerformLubedEffect(args.Args.Container.Owner, args.AppliedTo, status.Comp.SlipStrength))
            args.Args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnLubedEffectAttemptEvent(Entity<Containers.ContainerSlip.ContainerSlipImmuneComponent> entity, ref LubedEffectAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnLubedEffectAttemptEvent(Entity<Containers.ContainerSlip.ContainerSlipImmuneComponent> entity, ref InventoryRelayedEvent<LubedEffectAttemptEvent> args)
    {
        OnLubedEffectAttemptEvent(entity, ref args.Args);
    }

    public bool TryPerformLubedEffect(EntityUid containerEnt, EntityUid slipperyEnt, float throwStrength)
    {
        var attemptEv = new LubedEffectAttemptEvent();
        RaiseLocalEvent(containerEnt, ref attemptEv);
        if (attemptEv.Cancelled)
            return false;

        // Container can't handle the slipperiness

        if (_net.IsClient)
            return true; // Throwing isn't predicted so we don't want to predict setting coordinates, or it will look weird.

        _transform.SetCoordinates(slipperyEnt, Transform(containerEnt).Coordinates);
        _transform.AttachToGridOrMap(slipperyEnt); // Make sure it can be thrown
        _throwing.TryThrow(slipperyEnt, _random.NextVector2(), throwStrength, containerEnt);

        return true;
    }
}
