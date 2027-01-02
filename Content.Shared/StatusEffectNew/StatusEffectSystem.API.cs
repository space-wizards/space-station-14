using System.Diagnostics.CodeAnalysis;
using Content.Shared.StatusEffectNew.Components;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Shared.StatusEffectNew;

public sealed partial class StatusEffectsSystem
{
    /// <summary>
    /// Increments duration of status effect by <see cref="duration"/>.
    /// Tries to add status effect if it is not yet present on entity.
    /// </summary>
    /// <param name="target">The target entity to which the effect should be added.</param>
    /// <param name="effectProto">ProtoId of the status effect entity. Make sure it has StatusEffectComponent on it.</param>
    /// <param name="duration">Duration to add to the status effect (will attempt to add this to duration of existing status effect).
    /// Leave null and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>.
    /// Method will do nothing and return false if a value of zero is given.</param>
    /// <param name="delay">The delay of the effect. If a start time already exists, the closest time takes precedence. Leave null for the effect to be instant.</param>
    /// <param name="statusEffect">The EntityUid of the status effect we have just created or null if it doesn't exist.</param>
    /// <returns>True if effect exists and its duration is set properly, false in case effect cannot be applied.</returns>
    public bool TryAddStatusEffectDuration(
        EntityUid target,
        EntProtoId effectProto,
        [NotNullWhen(true)] out EntityUid? statusEffect,
        TimeSpan? duration,
        TimeSpan? delay = null
    )
    {
        // We check to make sure time is not zero here because sometimes you want to use TryAddStatusEffect to remove duration instead...
        if (duration == TimeSpan.Zero)
        {
            statusEffect = null;
            return false;
        }

        if (!TryGetStatusEffect(target, effectProto, out statusEffect))
            return TryAddStatusEffect(target, effectProto, out statusEffect, duration, delay);

        AddStatusEffectTime(statusEffect.Value, duration);
        UpdateStatusEffectDelay(statusEffect.Value, delay);

        return true;
    }


    ///<inheritdoc cref="TryAddStatusEffectDuration(EntityUid,EntProtoId,out EntityUid?,TimeSpan?,TimeSpan?)"/>
    public bool TryAddStatusEffectDuration(EntityUid target, EntProtoId effectProto, TimeSpan? duration, TimeSpan? delay = null)
    {
        return TryAddStatusEffectDuration(target, effectProto, out _, duration, delay);
    }

    /// <summary>
    /// Sets duration of status effect by <see cref="duration"/>.
    /// Tries to add status effect if it is not yet present on entity.
    /// </summary>
    /// <param name="target">The target entity to which the effect should be added.</param>
    /// <param name="effectProto">ProtoId of the status effect entity. Make sure it has StatusEffectComponent on it.</param>
    /// <param name="duration">Duration of status effect. Leave null and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>.
    /// If a value of zero/a negative value is given, this method will have no effect, and will return false.</param>
    /// <param name="delay">The delay of the effect. If a start time already exists, the closest time takes precedence. Leave null for the effect to be instant.
    /// Default behaviour (leaving delay unspecified) <b>will</b> cause the delay to be overwritten with null (zero delay). Please use <see cref="TrySetDuration"/> instead to preserve delays.</param>
    /// <param name="statusEffect">The EntityUid of the status effect we have just created or null if it doesn't exist.</param>
    /// <returns>True if effect exists and its duration is set properly, false in case effect cannot be applied. Delay adjustment success/failure is not reported.</returns>
    public bool TrySetStatusEffectDuration(
        EntityUid target,
        EntProtoId effectProto,
        [NotNullWhen(true)] out EntityUid? statusEffect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        if (duration <= TimeSpan.Zero)
        {
            statusEffect = null;
            return false;
        }

        if (!TryGetStatusEffect(target, effectProto, out statusEffect))
            return TryAddStatusEffect(target, effectProto, out statusEffect, duration, delay);

        if (!_effectQuery.TryComp(statusEffect, out var statusEffectComponent))
            return false;

        var endTime = delay == null || statusEffectComponent.Applied ? _timing.CurTime + duration : _timing.CurTime + delay + duration;
        SetStatusEffectEndTime(statusEffect.Value, endTime);
        UpdateStatusEffectDelay(statusEffect.Value, delay);

        return true;
    }

    /// <inheritdoc cref="TrySetStatusEffectDuration(EntityUid,EntProtoId,out EntityUid?,TimeSpan?,TimeSpan?)"/>
    public bool TrySetStatusEffectDuration(EntityUid target, EntProtoId effectProto, TimeSpan? duration = null, TimeSpan? delay = null)
    {
        return TrySetStatusEffectDuration(target, effectProto, out _, duration, delay);
    }

    /// <summary>
    /// Sets duration of status effect by <see cref="duration"/>.
    /// Tries to add status effect on a deferred basis if it is not yet present on entity.
    /// </summary>
    /// <param name="target">The target entity to which the effect should be added.</param>
    /// <param name="effectProto">ProtoId of the status effect entity. Make sure it has StatusEffectComponent on it.</param>
    /// <param name="duration">Duration of status effect. Leave null and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>.
    /// If a value of zero/a negative value is given, this method will have no effect, and will return false.</param>
    /// <param name="delay">The delay of the effect. If a start time already exists, the closest time takes precedence. Leave null for the effect to be instant.
    /// Default behaviour (leaving delay unspecified) <b>will</b> cause the delay to be overwritten with null (zero delay). Please use <see cref="TrySetDuration"/> instead to preserve delays.</param>
    /// <returns>On the nature of it being a deferred action, it cannot return a success/failure.</returns>
    [PublicAPI]
    public void TrySetStatusEffectDurationDeferred(EntityUid target,
        EntProtoId effectProto,
        TimeSpan? duration = null,
        TimeSpan? delay = null)
    {
        if (TrySetDuration(target, effectProto, duration))
            return;

        var data = new StatusEffectData(effectProto, duration, delay);
        _deferredAdditions.Add(new DeferredStatusEffectData(target, data));
    }

    /// <summary>
    /// Updates duration of effect to larger value between provided <see cref="duration"/> and current effect duration.
    /// Tries to add status effect if it is not yet present on entity.<br/>
    /// Use <see cref="TrySetDuration"/> to overwrite duration to a potentially smaller value.
    /// </summary>
    /// <param name="target">The target entity to which the effect should be added.</param>
    /// <param name="effectProto">ProtoId of the status effect entity. Make sure it has StatusEffectComponent on it.</param>
    /// <param name="duration">Duration of status effect. Leave null and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>. Method does nothing and returns false if duration ≤ 0.</param>
    /// <param name="delay">The delay of the effect. If a start time already exists, the closest time takes precedence. Leave null for the effect to be instant.
    /// Default behaviour (leaving delay unspecified) <b>will</b> cause the delay to be overwritten with null (zero delay). Please use <see cref="TrySetDuration"/> instead to preserve delays.</param>
    /// <param name="statusEffect">The EntityUid of the status effect we have just created or null if it doesn't exist.</param>
    /// <returns>True if effect exists and its duration is set properly, false in case effect cannot be applied.
    /// Delay adjustment success/failure is not reported.
    /// If the provided duration was greater than zero, but shorter than the existing duration of the status effect, this method will still return true, despite not adjusting the duration of the status effect.
    /// </returns>
    public bool TryUpdateStatusEffectDuration(
        EntityUid target,
        EntProtoId effectProto,
        [NotNullWhen(true)] out EntityUid? statusEffect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        if (duration <= TimeSpan.Zero)
        {
            statusEffect = null;
            return false;
        }

        if (!TryGetStatusEffect(target, effectProto, out statusEffect))
            return TryAddStatusEffect(target, effectProto, out statusEffect, duration, delay);

        if (!_effectQuery.TryComp(statusEffect, out var statusEffectComponent))
            return false;

        var endTime = delay == null || statusEffectComponent.Applied ? duration : delay + duration;
        UpdateStatusEffectTime(statusEffect.Value, endTime);
        UpdateStatusEffectDelay(statusEffect.Value, delay);

        return true;
    }

    /// <inheritdoc cref="TryUpdateStatusEffectDuration(EntityUid,EntProtoId,out EntityUid?,TimeSpan?,TimeSpan?)"/>
    public bool TryUpdateStatusEffectDuration(EntityUid target, EntProtoId effectProto, TimeSpan? duration = null, TimeSpan? delay = null)
    {
        return TryUpdateStatusEffectDuration(target, effectProto, out _, duration, delay);
    }

    /// <summary>
    /// Attempts to remove a status effect from an entity.
    /// Returns True if the status effect existed on the entity and was successfully removed, and False otherwise.
    /// </summary>
    public bool TryRemoveStatusEffect(EntityUid target, EntProtoId effectProto)
    {
        if (!_containerQuery.TryComp(target, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(effect);

            if (meta.EntityPrototype is null
                || meta.EntityPrototype != effectProto)
                continue;

            if (!_effectQuery.HasComp(effect))
                return false;

            QueueDel(effect);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether the specified entity is under a specific status effect.
    /// </summary>
    public bool HasStatusEffect(EntityUid target, EntProtoId effectProto)
    {
        if (!_containerQuery.TryComp(target, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is not null && meta.EntityPrototype == effectProto)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Attempting to retrieve the EntityUid of a status effect from an entity.
    /// </summary>
    public bool TryGetStatusEffect(EntityUid target, EntProtoId effectProto, [NotNullWhen(true)] out EntityUid? effect)
    {
        effect = null;
        if (!_containerQuery.TryComp(target, out var container))
            return false;

        foreach (var e in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(e);
            if (meta.EntityPrototype is not null && meta.EntityPrototype == effectProto)
            {
                effect = e;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Attempting to retrieve the time of a status effect from an entity.
    /// </summary>
    /// <param name="uid">The target entity on which the effect is applied.</param>
    /// <param name="effectProto">The prototype ID of the status effect to retrieve.</param>
    /// <param name="time">The output tuple containing the effect entity and its remaining time.</param>
    /// <param name="container">Optional. The status effect container component of the entity.</param>
    public bool TryGetTime(
        EntityUid uid,
        EntProtoId effectProto,
        out (EntityUid EffectEnt, TimeSpan? EndEffectTime, TimeSpan? StartEffectTime) time,
        StatusEffectContainerComponent? container = null
    )
    {
        time = default;
        if (!Resolve(uid, ref container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is not null && meta.EntityPrototype == effectProto)
            {
                if (!_effectQuery.TryComp(effect, out var effectComp))
                    return false;

                time = (effect, effectComp.EndEffectTime, effectComp.StartEffectTime);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Attempts to get the maximum time left for a given Status Effect Component, returns false if no such
    /// component exists.
    /// </summary>
    /// <param name="uid">The target entity on which the effect is applied.</param>
    /// <param name="time">Returns the EntityUid of the status effect with the most time left, and the end effect time
    /// of that status effect.</param>
    /// <returns> True if a status effect entity with the given component exists</returns>
    public bool TryGetMaxTime<T>(EntityUid uid, out (EntityUid EffectEnt, TimeSpan? EndEffectTime) time) where T : IComponent
    {
        time = default;
        if (!TryEffectsWithComp<T>(uid, out var status))
            return false;

        time.EndEffectTime = TimeSpan.Zero;

        foreach (var effect in status)
        {
            if (effect.Comp2.EndEffectTime == null)
            {
                time = (effect.Owner, null);
                return true;
            }

            if (effect.Comp2.EndEffectTime > time.EndEffectTime)
                time = (effect.Owner, effect.Comp2.EndEffectTime);
        }
        return true;
    }

    /// <summary>
    /// Attempts to edit the remaining time for a status effect on an entity.
    /// No effect (returning false) if the status effect isn't already on the entity.
    /// </summary>
    /// <param name="uid">The target entity on which the effect is applied.</param>
    /// <param name="effectProto">The prototype ID of the status effect to modify.</param>
    /// <param name="time">
    /// The time adjustment to apply to the status effect. Positive values extend the duration,
    /// while negative values reduce it. Null makes it permanent.
    /// </param>
    /// <returns> True if duration was edited successfully, false otherwise.</returns>
    public bool TryAddTime(EntityUid uid, EntProtoId effectProto, TimeSpan? time)
    {
        if (!_containerQuery.TryComp(uid, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is not null && meta.EntityPrototype == effectProto)
            {
                AddStatusEffectTime(effect, time);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// A method which specifically removes time from a status effect, or removes the status effect if time is null.
    /// No effect (returning false) if the status effect isn't already on the entity.
    /// </summary>
    /// <param name="uid">The target entity on which the effect is applied.</param>
    /// <param name="effectProto">The prototype ID of the status effect to modify.</param>
    /// <param name="time">
    /// The time adjustment to apply to the status effect. Positive values reduce the duration,
    /// while negative values extend it. Null removes the status effect.
    /// </param>
    /// <returns> True if duration was edited successfully, false otherwise.</returns>
    public bool TryRemoveTime(EntityUid uid, EntProtoId effectProto, TimeSpan? time)
    {
        return time == null ? TryRemoveStatusEffect(uid, effectProto) : TryAddTime(uid, effectProto, - time.Value);
    }

    /// <summary>
    /// Attempts to set the end time for an existing status effect on an entity (as in the exact timespan when the effect will end).
    /// Does nothing if this effect is not present on the entity.
    /// </summary>
    /// <param name="uid">The target entity on which the effect is applied.</param>
    /// <param name="effectProto">The prototype ID of the status effect to modify.</param>
    /// <param name="time">The new end time for the status effect. Null makes the effect last indefinitely.</param>
    /// <returns> True if end time was set successfully, false otherwise.</returns>
    public bool TrySetTime(EntityUid uid, EntProtoId effectProto, TimeSpan? time)
    {
        if (!_containerQuery.TryComp(uid, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is not null && meta.EntityPrototype == effectProto)
            {
                SetStatusEffectEndTime(effect, time);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Attempts to set a new duration for an existing status effect on an entity.
    /// Does nothing if this effect is not present on the entity.
    /// </summary>
    /// <param name="uid">The target entity on which the effect is applied.</param>
    /// <param name="effectProto">The prototype ID of the status effect to modify.</param>
    /// <param name="duration">The new duration for the status effect. Null makes the effect last indefinitely.</param>
    /// <returns> True if end time was set successfully, false otherwise.</returns>
    public bool TrySetDuration(EntityUid uid, EntProtoId effectProto, TimeSpan? duration)
    {
        if (!_containerQuery.TryComp(uid, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is not null && meta.EntityPrototype == effectProto)
            {
                if (duration is null)
                {
                    SetStatusEffectEndTime(effect, null);
                    return true;
                }
                if (!_effectQuery.TryComp(effect, out var effectComp))
                    continue;

                SetStatusEffectEndTime(effect, effectComp.StartEffectTime + duration.Value);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Checks if the specified component is present on any of the entity's status effects.
    /// </summary>
    public bool HasEffectComp<T>(EntityUid? target) where T : IComponent
    {
        if (!_containerQuery.TryComp(target, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            if (HasComp<T>(effect))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns all status effects that have the specified component.
    /// </summary>
    /// <returns>Returns true if any entity with the specified component is found.</returns>
    public bool TryEffectsWithComp<T>(EntityUid? target, [NotNullWhen(true)] out HashSet<Entity<T, StatusEffectComponent>>? effects) where T : IComponent
    {
        effects = null;
        if (!_containerQuery.TryComp(target, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            if (!_effectQuery.TryComp(effect, out var statusComp))
                continue;

            if (TryComp<T>(effect, out var comp))
            {
                effects ??= [];
                effects.Add((effect, comp, statusComp));
            }
        }

        return effects is not null;
    }

    /// <summary>
    /// Helper function for calculating how long it takes for all effects with a particular component to disappear. Useful for overlays.
    /// </summary>
    /// <param name="target">An entity from which status effects are checked.</param>
    /// <param name="endTime">The farthest end time of effects with this component is returned. Can be null if one of the effects is infinite.</param>
    /// <returns>True if effects with the specified component were found, or False if there are no such effects.</returns>
    public bool TryGetEffectsEndTimeWithComp<T>(EntityUid? target, out TimeSpan? endTime) where T : IComponent
    {
        endTime = _timing.CurTime;
        if (!_containerQuery.TryComp(target, out var container))
            return false;

        foreach (var effect in container.ActiveStatusEffects?.ContainedEntities ?? [])
        {
            if (!HasComp<T>(effect))
                continue;

            if (!_effectQuery.TryComp(effect, out var statusComp))
                continue;

            if (statusComp.EndEffectTime is null)
            {
                endTime = null;
                return true; //This effect never ends, so we return null at endTime, but return true that there is time.
            }

            if (statusComp.EndEffectTime > endTime)
                endTime = statusComp.EndEffectTime;
        }

        return endTime is not null;
    }

    /// <summary>
    /// Enumerates through and returns all status effects on an entity
    /// </summary>
    /// <param name="container">Status effect container we're enumerating through</param>
    /// <returns>All status effects in this container</returns>
    public IEnumerable<Entity<StatusEffectComponent>> EnumerateStatusEffects(
        Entity<StatusEffectContainerComponent?> container)
    {
        if (!_containerQuery.Resolve(container, ref container.Comp, false) || container.Comp.ActiveStatusEffects == null)
            yield break;

        foreach (var effect in container.Comp.ActiveStatusEffects.ContainedEntities)
        {
            if (_effectQuery.TryComp(effect, out var status))
                yield return (effect, status);
        }
    }

    /// <summary>
    /// Enumerates through all status effects on an entity. Returning those with a {T} status effect.
    /// </summary>
    /// <param name="container">Status effect container we're enumerating through</param>
    /// <typeparam name="T">Component we're looking for on each status effect</typeparam>
    /// <returns>All status effects with {T} component in this container</returns>
    public IEnumerable<Entity<StatusEffectComponent, T>> EnumerateStatusEffects<T>(
        Entity<StatusEffectContainerComponent?> container) where T : Component
    {
        if (!_containerQuery.Resolve(container, ref container.Comp, false) || container.Comp.ActiveStatusEffects == null)
            yield break;

        foreach (var effect in container.Comp.ActiveStatusEffects.ContainedEntities)
        {
            if (_effectQuery.TryComp(effect, out var status) && TryComp<T>(effect, out var comp))
                yield return (effect, status,  comp);
        }
    }

    /// <inhereitdoc cref="EnumerateStatusEffects{T}(Entity{StatusEffectContainerComponent})"/>
    public IEnumerable<Entity<StatusEffectComponent, T>> EnumerateStatusEffects<T>(
        Entity<StatusEffectContainerComponent?> container,
        EntityQuery<T> query) where T : Component
    {
        if (!_containerQuery.Resolve(container, ref container.Comp, false) || container.Comp.ActiveStatusEffects == null)
            yield break;

        foreach (var effect in container.Comp.ActiveStatusEffects.ContainedEntities)
        {
            if (_effectQuery.TryComp(effect, out var status) && query.TryComp(effect, out var comp))
                yield return (effect, status,  comp);
        }
    }
}
