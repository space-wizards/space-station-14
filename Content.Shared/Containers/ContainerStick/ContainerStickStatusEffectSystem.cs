using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Shared.Containers.ContainerStick;

/// <summary>
/// Manager for <see cref="ContainerStickStatusEffectComponent"/>.
/// </summary>
public sealed partial class ContainerStickStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnPickupAttemptEvent(Entity<ContainerStickStatusEffectComponent> status, ref StatusEffectRelayedEvent<GettingPickedUpAttemptEvent> args)
    {
        var ev = new GluedEffectAttemptEvent();
        RaiseLocalEvent(args.Args.User, ref ev);

        if (ev.Unstick)
            status.Comp.ForcePickup = true;
    }

    [SubscribeLocalEvent]
    private void OnRemovedAttempt(Entity<ContainerStickStatusEffectComponent> status, ref StatusEffectRelayedEvent<ContainerGettingRemovedAttemptEvent> args)
    {
        if (_timing.ApplyingState)
            return;

        if (status.Comp.ForcePickup) // An entity with immunity is picking this up
            return;

        var ev = new GluedEffectAttemptEvent();
        RaiseLocalEvent(args.Args.Container.Owner, ref ev);

        if (ev.Unstick)
            return;

        // The container isn't immune to getting stuck
        args.Args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnEntGotRemoved(Entity<ContainerStickStatusEffectComponent> status, ref StatusEffectRelayedEvent<EntGotRemovedFromContainerMessage> args)
    {
        status.Comp.ForcePickup = false; // Reset for the next pickup attempt
    }

    [SubscribeLocalEvent]
    private void OnUnstickAttemptEvent(Entity<ContainerStickImmuneComponent> entity, ref GluedEffectAttemptEvent args)
    {
        args.Unstick = true;
    }

    [SubscribeLocalEvent]
    private void OnUnstickEffectAttemptEvent(Entity<ContainerStickImmuneComponent> entity, ref InventoryRelayedEvent<GluedEffectAttemptEvent> args)
    {
        OnUnstickAttemptEvent(entity, ref args.Args);
    }
}
