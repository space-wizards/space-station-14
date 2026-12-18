using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Robust.Shared.Prototypes;

namespace Content.Shared.Damage.Systems;

/// <summary>
///     Raised before damage is done, so stuff can cancel it if necessary.
/// </summary>
[ByRefEvent]
public record struct BeforeDamageChangedEvent(DamageSpecifier Damage, EntityUid? Origin = null, bool Cancelled = false);

/// <summary>
///     Raised on an entity when damage is about to be dealt,
///     in case anything else needs to modify it other than the base
///     damageable component.
///
///     For example, armor.
/// </summary>
public sealed class DamageModifyEvent(DamageSpecifier damage, EntityUid? origin = null)
    : EntityEventArgs, IInventoryRelayEvent
{
    /// <inheritdoc/>
    /// <remarks>
    ///     Whenever locational damage is a thing, this should just check only that bit of armor.
    /// </remarks>
    public SlotFlags TargetSlots => ~SlotFlags.POCKET;

    /// <summary>
    ///     Contains the original damage, prior to any modifers.
    /// </summary>
    public readonly DamageSpecifier OriginalDamage = damage;

    /// <summary>
    ///     Contains the damage after modifiers have been applied.
    ///     This is the damage that will be inflicted.
    /// </summary>
    public DamageSpecifier Damage = damage;

    /// <summary>
    ///     Contains the entity which caused the damage, if any was responsible.
    /// </summary>
    public readonly EntityUid? Origin = origin;
}

/// <summary>
/// Event raised when an entity with <see cref="DamageableComponent"/> has taken some amount of damage.
/// </summary>
/// <param name="Damage">The amount of damage the entity is being subject to.</param>
/// <param name="Origin">The originator of the damage</param>
/// <param name="InterruptsDoAfters">If the damage being dealt will interrupt do-afters</param>
[ByRefEvent]
public readonly record struct DamageDealtEvent(DamageSpecifier Damage, EntityUid? Origin, DamageableComponent Damageable, bool InterruptsDoAfters)
{
    /// <summary>
    /// A cached version of <see cref="DamageSpecifier.AnyPositive"/> for <see cref="Damage"/>.
    /// </summary>
    public readonly bool AnyPositive = Damage.AnyPositive();

    /// <summary>
    /// A cached version of <see cref="DamageSpecifier.AnyNegative"/> for <see cref="Damage"/>.
    /// </summary>
    public readonly bool AnyNegative = Damage.AnyNegative();

    /// <summary>
    /// A cached value of <see cref="DamageSpecifier.GetTotal"/> for <see cref="Damage"/>.
    /// </summary>
    public readonly FixedPoint2 Total = Damage.GetTotal();

    /// <summary>
    /// A cached value of the <see cref="DamageableComponent"/> for the entity this is being called on.
    /// </summary>
    public readonly DamageableComponent Damageable = Damageable;
}

/// <summary>
/// Event raised when an entity with <see cref="DamageableComponent"/> has taken some amount of damage.
/// It is called after <see cref="DamageDealtEvent"/> has already been handled by the damage model.
/// It would be more accurate to think of this as a PostDamageChangedEvent
/// </summary>
public sealed class DamageChangedEvent : EntityEventArgs
{
    /// <summary>
    ///     This is the component whose damage was changed.
    /// </summary>
    /// <remarks>
    ///     Given that nearly every component that cares about a change in the damage, needs to know the
    ///     current damage values, directly passing this information prevents a lot of duplicate
    ///     Owner.TryGetComponent() calls.
    /// </remarks>
    public readonly DamageableComponent Damageable;

    /// <summary>
    ///     The amount by which the damage has changed. If the damage was set directly to some number, this will be
    ///     null.
    /// </summary>
    public readonly DamageSpecifier? DamageDelta;

    /// <summary>
    ///     Was any of the damage change dealing damage, or was it all healing?
    /// </summary>
    public readonly bool DamageIncreased;

    /// <summary>
    ///     Does this event interrupt DoAfters?
    ///     Note: As provided in the constructor, this *does not* account for DamageIncreased.
    ///     As written into the event, this *does* account for DamageIncreased.
    /// </summary>
    public readonly bool InterruptsDoAfters;

    /// <summary>
    ///     Contains the entity which caused the change in damage, if any was responsible.
    /// </summary>
    public readonly EntityUid? Origin;

    public DamageChangedEvent(
        DamageableComponent damageable,
        DamageSpecifier? damageDelta,
        bool interruptsDoAfters,
        EntityUid? origin
    )
    {
        Damageable = damageable;
        DamageDelta = damageDelta;
        Origin = origin;

        if (DamageDelta is null)
            return;

        foreach (var damageChange in DamageDelta.DamageDict.Values)
        {
            if (damageChange <= 0)
                continue;

            DamageIncreased = true;

            break;
        }

        InterruptsDoAfters = interruptsDoAfters && DamageIncreased;
    }
}

/// <summary>
/// Raised by <see cref="DamageableSystem.CanBeDamagedBy"/> when finding if an entity can
/// be damaged by a specific <see cref="DamageTypePrototype">.
/// </summary>
[ByRefEvent]
public sealed class GetCanBeDamagedByEvent(ProtoId<DamageTypePrototype> type) : EntityEventArgs
{
    /// <summary>
    /// The type of damage which is checked.
    /// </summary>
    public readonly ProtoId<DamageTypePrototype> Type = type;
    /// <summary>
    /// If the entity the event was raised on can take damage of the given type.
    /// </summary>
    public bool CanDamage = false;
}

/// <summary>
/// Raised by <see cref="DamageableSystem.CanBeDamagedBy"/> when finding if an entity can
/// be damaged by a any given <see cref="DamageContainerPrototype">.
/// </summary>
[ByRefEvent]
public sealed class GetCanBeDamagedByContainerEvent(HashSet<ProtoId<DamageContainerPrototype>> containers) : EntityEventArgs
{
    /// <summary>
    /// List of damage containers.
    /// If any damage container matches it will return true
    /// </summary>
    public readonly HashSet<ProtoId<DamageContainerPrototype>> Containers = containers;
    /// <summary>
    /// If the entity the event was raised on can take damage from any of the given containers.
    /// </summary>
    public bool CanDamage = false;
}

/// <summary>
/// Raised on an entity from <see cref="DamageableSystem.ClearAllDamage"/>.
/// Clears all the damage on the entity.
/// </summary>
[ByRefEvent]
public record struct ClearAllDamageEvent();

/// <summary>
/// Raised on an entity from <see cref="DamageableSystem.GetDamageModel"/>.
/// Returns the damage models used on the entity.
/// </summary>
[ByRefEvent]
public sealed class GetDamageModelEvent() : EntityEventArgs
{
    /// <summary>
    /// The damage model/models used on the entity.
    /// Some damage models may be compatible, in which case this may return multiple flags.
    /// </summary>
    public DamageModel Model = DamageModel.None;
}

/// <summary>
/// Raised on an entity from <see cref="DamageableSystem.CopyComponent"/>.
/// Used to copy the damage model components from one entity to another.
/// This is raised on the source of the components.
/// </summary>
/// <param name="CloneUid"> The entity to clone the components to. </param>
[ByRefEvent]
public record struct DamageModelCloningEvent(EntityUid CloneUid);
