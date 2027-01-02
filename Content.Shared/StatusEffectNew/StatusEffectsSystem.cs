using Content.Shared.Rejuvenate;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using System.Diagnostics.CodeAnalysis;

namespace Content.Shared.StatusEffectNew;

/// <summary>
/// This system controls status effects, their lifetime, and provides an API for adding them to entities,
/// removing them from entities, or getting information about current effects on entities.
/// </summary>
public sealed partial class StatusEffectsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [Dependency] private EntityQuery<StatusEffectContainerComponent> _containerQuery;
    [Dependency] private EntityQuery<StatusEffectComponent> _effectQuery;

    /// <summary>
    /// A list of status effects to add in the update loop.
    /// This prevents illegally modifying an enumeration for example,
    /// when an update loop iterates through status effects and adds one.
    /// </summary>
    private List<DeferredStatusEffectData> _deferredAdditions = [];

    public override void Initialize()
    {
        base.Initialize();

        InitializeRelay();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StatusEffectComponent>();
        while (query.MoveNext(out var ent, out var effect))
        {
            TryApplyStatusEffect((ent, effect));

            if (effect.EndEffectTime is null)
                continue;

            if (_timing.CurTime < effect.EndEffectTime)
                continue;

            if (effect.AppliedTo is null)
                continue;

            QueueDel(ent);
        }

        foreach (var effectToAdd in _deferredAdditions)
        {
            TrySetStatusEffectDuration(effectToAdd.Target,
                effectToAdd.Data.StatusEffect,
                effectToAdd.Data.Duration,
                effectToAdd.Data.Delay);
        }

        _deferredAdditions.Clear();
    }

    [SubscribeLocalEvent]
    private void OnStatusContainerInit(Entity<StatusEffectContainerComponent> ent, ref ComponentInit args)
    {
        ent.Comp.ActiveStatusEffects =
            _container.EnsureContainer<Container>(ent, StatusEffectContainerComponent.ContainerId);
        // We show the contents of the container to allow status effects to have visible sprites.
        ent.Comp.ActiveStatusEffects.ShowContents = true;
        ent.Comp.ActiveStatusEffects.OccludesLight = false;
    }

    [SubscribeLocalEvent]
    private void OnStatusContainerShutdown(Entity<StatusEffectContainerComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.ActiveStatusEffects is { } container)
            _container.ShutdownContainer(container);
    }

    [SubscribeLocalEvent]
    private void OnEntityInserted(Entity<StatusEffectContainerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (_timing.ApplyingState)
            return;

        if (args.Container.ID != StatusEffectContainerComponent.ContainerId)
            return;

        if (!_effectQuery.TryComp(args.Entity, out var statusComp))
            return;

        // Make sure AppliedTo is set correctly so events can rely on it
        if (statusComp.AppliedTo != ent)
        {
            statusComp.AppliedTo = ent;
            DirtyField(args.Entity, statusComp, nameof(StatusEffectComponent.AppliedTo));
        }
    }

    [SubscribeLocalEvent]
    private void OnEntityRemoved(Entity<StatusEffectContainerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != StatusEffectContainerComponent.ContainerId)
            return;

        if (!_effectQuery.TryComp(args.Entity, out var statusComp))
            return;

        var ev = new StatusEffectRemovedEvent(ent);
        RaiseLocalEvent(args.Entity, ref ev);

        // Clear AppliedTo after events are handled so event handlers can use it.
        if (statusComp.AppliedTo == null)
            return;

        // Why not just delete it? Well, that might end up being best, but this
        // could theoretically allow for moving status effects from one entity
        // to another. That might be good to have for polymorphs or something.
        statusComp.AppliedTo = null;
        Dirty(args.Entity, statusComp);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<RejuvenateRemovedStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<RejuvenateEvent> args)
    {
        QueueDel(ent.Owner);
    }

    /// <summary>
    /// Applies the status effect, i.e. starts it after it has been added. Ensures delayed start times trigger when they should.
    /// </summary>
    /// <param name="statusEffectEnt">The status effect entity.</param>
    /// <returns>Returns true if the effect is applied.</returns>
    private bool TryApplyStatusEffect(Entity<StatusEffectComponent> statusEffectEnt)
    {
        if (statusEffectEnt.Comp.Applied ||
            statusEffectEnt.Comp.AppliedTo == null ||
            _timing.CurTime < statusEffectEnt.Comp.StartEffectTime)
            return false;

        var ev = new StatusEffectAppliedEvent(statusEffectEnt.Comp.AppliedTo.Value);
        RaiseLocalEvent(statusEffectEnt, ref ev);

        statusEffectEnt.Comp.Applied = true;

        return true;
    }

    public bool CanAddStatusEffect(EntityUid uid, EntProtoId effectProto)
    {
        if (!ProtoMan.Resolve(effectProto, out var effectProtoData))
            return false;

        if (!effectProtoData.TryComp<StatusEffectComponent>(out var effectProtoComp, Factory))
            return false;

        if (!_whitelist.CheckBoth(uid, effectProtoComp.Blacklist, effectProtoComp.Whitelist))
            return false;

        var ev = new BeforeStatusEffectAddedEvent(effectProto);
        RaiseLocalEvent(uid, ref ev);

        if (ev.Cancelled)
            return false;

        return true;
    }

    /// <summary>
    /// Attempts to add a status effect to the specified entity. Returns True if the effect is added, does not check if one
    /// already exists as it's intended to be called after a check for an existing effect has already failed.
    /// </summary>
    /// <param name="target">The target entity to which the effect should be added.</param>
    /// <param name="effectProto">ProtoId of the status effect entity. Make sure it has StatusEffectComponent on it.</param>
    /// <param name="duration">Duration of status effect. Leave null (default behaviour) and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>.</param>
    /// <param name="delay">The delay of the effect. Leave null (default behaviour) and the effect will be immediate.</param>
    /// <param name="statusEffect">The EntityUid of the status effect we have just created or null if we couldn't create one.</param>
    private bool TryAddStatusEffect(
        EntityUid target,
        EntProtoId effectProto,
        [NotNullWhen(true)] out EntityUid? statusEffect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        statusEffect = null;

        if (duration <= TimeSpan.Zero)
            return false;

        if (!CanAddStatusEffect(target, effectProto))
            return false;

        EnsureComp<StatusEffectContainerComponent>(target);

        // And only if all checks passed we spawn the effect
        if (!PredictedTrySpawnInContainer(effectProto,
                target,
                StatusEffectContainerComponent.ContainerId,
                out var effect))
            return false;

        if (!_effectQuery.TryComp(effect, out var effectComp))
            return false;

        statusEffect = effect;

        var endTime = delay == null ? _timing.CurTime + duration : _timing.CurTime + delay + duration;
        SetStatusEffectEndTime((effect.Value, effectComp), endTime);
        var startTime = delay == null ? _timing.CurTime : _timing.CurTime + delay.Value;
        SetStatusEffectStartTime(effect.Value, startTime);

        TryApplyStatusEffect((statusEffect.Value, effectComp));

        return true;
    }

    /// <summary>
    ///  Sets a new duration for a given status effect (cannot shorten the duration).
    /// </summary>
    /// <param name="effect">The status effect entity.</param>
    /// <param name="duration">New duration for the effect (ends at <c>duration</c> time after current time). If null, effect lasts indefinitely.
    /// If the new duration is shorter than the existing duration, the existing duration will remain unchanged.</param>
    private void UpdateStatusEffectTime(Entity<StatusEffectComponent?> effect, TimeSpan? duration)
    {
        if (!_effectQuery.Resolve(effect, ref effect.Comp))
            return;

        // It's already infinitely long
        if (effect.Comp.EndEffectTime is null)
            return;

        TimeSpan? newEndTime = null;

        if (duration is not null)
        {
            // Don't update time to a smaller timespan...
            newEndTime = _timing.CurTime + duration.Value;
            if (effect.Comp.EndEffectTime >= newEndTime)
                return;
        }

        SetStatusEffectEndTime(effect, newEndTime);
    }

    /// <summary>
    ///  Sets a new delay for a given status effect. Does nothing if the effect has already started. Cannot lengthen existing delay; but can make it start sooner/instantly.
    /// </summary>
    /// <param name="effect">The status effect entity.</param>
    /// <param name="delay">New delay for the effect (starts at <c>delay</c> time after current time). If null, the effect starts instantly.</param>
    private void UpdateStatusEffectDelay(Entity<StatusEffectComponent?> effect, TimeSpan? delay)
    {
        if (!_effectQuery.Resolve(effect, ref effect.Comp))
            return;

        // It's already started!
        if (_timing.CurTime >= effect.Comp.StartEffectTime)
            return;

        var newStartTime = _timing.CurTime;

        if (delay is not null)
        {
            // Don't update time to a smaller timespan...
            newStartTime += delay.Value;
            if (effect.Comp.StartEffectTime < newStartTime)
                return;
        }

        SetStatusEffectStartTime(effect, newStartTime);
    }

    /// <summary>
    /// Adds to the duration of the status effect.
    /// </summary>
    /// <param name="effect">The status effect entity.</param>
    /// <param name="delta">Amount of time to add to the duration of the status effect. If null, effect will last indefinitely. No impact if effect is already indefinite.</param>
    private void AddStatusEffectTime(Entity<StatusEffectComponent?> effect, TimeSpan? delta)
    {
        if (!_effectQuery.Resolve(effect, ref effect.Comp))
            return;

        // It's already infinitely long can't add or subtract from infinity...
        if (effect.Comp.EndEffectTime is null)
            return;

        // set the end time to null if delta is null. Otherwise, add delta to the current end time.
        SetStatusEffectEndTime((effect, effect.Comp),
            delta is null ? null : effect.Comp.EndEffectTime.Value + delta.Value
        );
    }

    /// <summary>
    /// Sets the end time for the status effect.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <param name="endTime">The new end time for the status effect. If null, the effect will last indefinitely.</param>
    private void SetStatusEffectEndTime(Entity<StatusEffectComponent?> ent, TimeSpan? endTime)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.EndEffectTime == endTime)
            return;

        ent.Comp.EndEffectTime = endTime;

        if (ent.Comp.AppliedTo is not { } appliedTo)
            return; // Not much we can do!

        var ev = new StatusEffectEndTimeUpdatedEvent(appliedTo, endTime);
        RaiseLocalEvent(ent, ref ev);

        DirtyField(ent, ent.Comp, nameof(StatusEffectComponent.EndEffectTime));
    }

    private void SetStatusEffectStartTime(Entity<StatusEffectComponent?> ent, TimeSpan startTime)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.StartEffectTime == startTime)
            return;

        ent.Comp.StartEffectTime = startTime;

        if (ent.Comp.AppliedTo is not { } appliedTo)
            return; // Not much we can do!

        var ev = new StatusEffectStartTimeUpdatedEvent(appliedTo, startTime);
        RaiseLocalEvent(ent, ref ev);

        DirtyField(ent, ent.Comp, nameof(StatusEffectComponent.StartEffectTime));
    }
}

/// <summary>
/// Calls on effect entity, when a status effect is applied.
/// </summary>
[ByRefEvent]
public readonly record struct StatusEffectAppliedEvent(EntityUid Target);

/// <summary>
/// Calls on effect entity, when a status effect is removed.
/// </summary>
[ByRefEvent]
public readonly record struct StatusEffectRemovedEvent(EntityUid Target);

/// <summary>
/// Raised on an entity before a status effect is added to determine if adding it should be cancelled.
/// </summary>
[ByRefEvent]
public record struct BeforeStatusEffectAddedEvent(EntProtoId Effect, bool Cancelled = false);

/// <summary>
/// Raised on an effect entity when its <see cref="StatusEffectComponent.EndEffectTime"/> is updated in any way.
/// </summary>
/// <param name="Target">The entity the effect is attached to.</param>
/// <param name="EndTime">The new end time of the status effect, included for convenience.</param>
[ByRefEvent]
public record struct StatusEffectEndTimeUpdatedEvent(EntityUid Target, TimeSpan? EndTime);

/// <summary>
/// Raised on an effect entity when its <see cref="StatusEffectComponent.StartEffectTime"/> is updated in any way.
/// </summary>
/// <param name="Target">The entity the effect is attached to.</param>
/// <param name="StartTime">The new start time of the status effect, included for convenience.</param>
[ByRefEvent]
public record struct StatusEffectStartTimeUpdatedEvent(EntityUid Target, TimeSpan? StartTime);

/// <summary>
/// A struct storing the data of a status effect.
/// </summary>
/// <param name="StatusEffect"> The prototype of the status effect. </param>
/// <param name="Duration"> The duration of the status effect. If null, it's permanent. </param>
/// <param name="Delay"> The delay before the status effect starts to work. If null, it immediately starts on application. </param>
[DataRecord]
public partial record struct StatusEffectData(EntProtoId StatusEffect, TimeSpan? Duration, TimeSpan? Delay);

/// <summary>
/// A struct that stores the data for deferred additions of status effects to avoid modifying active enumerations.
/// </summary>
/// <param name="Target"> The entity who is gaining the status effect. </param>
public record struct DeferredStatusEffectData(EntityUid Target, StatusEffectData Data);
