using Content.Shared.ActionBlocker;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared.Movement.Pulling.Systems;

/// <summary>
/// Handles status effect component <see cref="BlockMovementWhenPulledStatusEffectComponent"/>.
/// </summary>
public sealed partial class BlockMovementWhenPulledStatusEffectSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlockMovementWhenPulledStatusEffectComponent, StatusEffectRelayedEvent<PullStartedMessage>>(OnPullMessage);
        SubscribeLocalEvent<BlockMovementWhenPulledStatusEffectComponent, StatusEffectRelayedEvent<PullStoppedMessage>>(OnPullMessage);
    }

    /// <summary> Forces update of 'CanMove', which will lead to <see cref="OnUpdateCanMove"/> invocation. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<BlockMovementWhenPulledStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        _actionBlocker.UpdateCanMove(args.Target);
    }

    /// <summary> Forces update of 'CanMove', which will lead to <see cref="OnUpdateCanMove"/> invocation. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectRemoved(Entity<BlockMovementWhenPulledStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        _actionBlocker.UpdateCanMove(args.Target);
    }

    /// <summary> Forces update of 'CanMove', which will lead to <see cref="OnUpdateCanMove"/> invocation. </summary>
    private void OnPullMessage<T>(Entity<BlockMovementWhenPulledStatusEffectComponent> ent, ref StatusEffectRelayedEvent<T> args)
    {
        if (Comp<StatusEffectComponent>(ent).AppliedTo is not { } target)
            return;

        _actionBlocker.UpdateCanMove(target);
    }

    /// <summary> If entity being pulled - it should not be able to move. </summary>
    [SubscribeLocalEvent]
    private void OnUpdateCanMove(Entity<BlockMovementWhenPulledStatusEffectComponent> ent, ref StatusEffectRelayedEvent<UpdateCanMoveEvent> args)
    {
        if (Comp<StatusEffectComponent>(ent).AppliedTo is not { } target)
            return;

        if (!TryComp<PullableComponent>(target, out var pullable) || !pullable.BeingPulled)
            return;

        args.Args.Cancel();
    }
}
