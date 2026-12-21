using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Robust.Shared.Prototypes;
using System.Collections.Immutable;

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
public record struct DamageDealtEvent(DamageSpecifier Damage, EntityUid? Origin, bool InterruptsDoAfters)
{
    private bool? _anyPositive;
    private bool? _anyNegative;
    private FixedPoint2? _total;

    /// <summary>
    /// A cached version of <see cref="DamageSpecifier.AnyPositive"/> for <see cref="Damage"/>.
    /// </summary>
    public bool AnyPositive => _anyPositive ??= Damage.AnyPositive();

    /// <summary>
    /// A cached version of <see cref="DamageSpecifier.AnyNegative"/> for <see cref="Damage"/>.
    /// </summary>
    public bool AnyNegative => _anyNegative ??= Damage.AnyNegative();

    /// <summary>
    /// A cached value of <see cref="DamageSpecifier.GetTotal"/> for <see cref="Damage"/>.
    /// </summary>
    public FixedPoint2 Total => _total ??= Damage.GetTotal();
}

/// <summary>
/// Event raised when an entity with <see cref="DamageableComponent"/> has taken some amount of damage.
/// It is called after <see cref="DamageDealtEvent"/> has already been handled by the damage model.
/// </summary>
/// <remarks>
/// It would be more accurate to think of this as a PostDamageChangedEvent.
/// </remarks>
[Obsolete("Will be replaced with damage-model specific events; general 'took damage' can be served by DamageDealtEvent")]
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
/// Raised by <see cref="DamageableSystem.CanBeDamagedBy(Robust.Shared.GameObjects.Entity{Content.Shared.Damage.Components.DamageableComponent?},Robust.Shared.Prototypes.ProtoId{Content.Shared.Damage.Prototypes.DamageTypePrototype},System.Collections.Immutable.ImmutableArray{Robust.Shared.Prototypes.ProtoId{Content.Shared.Damage.Systems.DamageModelPrototype}}?)" /> when finding if an entity can
/// be damaged by a specific <see cref="DamageTypePrototype"/>.
/// </summary>
/// <param name="Type"> The type of damage which is checked. </param>
/// <param name="Model"> The damage models this event should be raised on. </param>
[ByRefEvent]
public record struct GetCanBeDamagedByEvent(ProtoId<DamageTypePrototype> Type, ImmutableArray<ProtoId<DamageModelPrototype>> Model)
{
    /// <summary>
    /// If the entity the event was raised on can take damage of the given type.
    /// </summary>
    public bool CanDamage = false;
}

/// <summary>
/// Raised by <see cref="DamageableSystem.CanBeDamagedBy(Robust.Shared.GameObjects.Entity{Content.Shared.Damage.Components.DamageableComponent?},Robust.Shared.Prototypes.ProtoId{Content.Shared.Damage.Prototypes.DamageTypePrototype},System.Collections.Immutable.ImmutableArray{Robust.Shared.Prototypes.ProtoId{Content.Shared.Damage.Systems.DamageModelPrototype}}?)" /> when finding if an entity can
/// be damaged by any given <see cref="DamageContainerPrototype" />.
/// </summary>
/// <param name="Containers"> List of damage containers. If any damage container matches it will return true. </param>
/// <param name="Model"> The damage models this event should be raised on. </param>
[ByRefEvent]
public record struct GetCanBeDamagedByContainerEvent(HashSet<ProtoId<DamageContainerPrototype>> Containers, ImmutableArray<ProtoId<DamageModelPrototype>> Model)
{
    /// <summary>
    /// If the entity the event was raised on can take damage from any of the given containers.
    /// </summary>
    public bool CanDamage = false;
}

/// <summary>
/// Raised on an entity from <see cref="DamageableSystem.ClearAllDamage"/>.
/// Clears all the damage on the entity.
/// </summary>
/// <param name="Model"> The damage models this event should be raised on. </param>
[ByRefEvent]
public readonly record struct ClearAllDamageEvent(ImmutableArray<ProtoId<DamageModelPrototype>> Model);

/// <summary>
/// Raised on an entity from <see cref="DamageableSystem.GetDamageModel"/>.
/// Returns the damage models used on the entity.
/// </summary>
[ByRefEvent]
public record struct GetDamageModelEvent(ImmutableArray<ProtoId<DamageModelPrototype>> Model);

/// <summary>
/// Raised on an entity from <see cref="DamageableSystem.CopyComponent"/>.
/// Used to copy the damage model components from one entity to another.
/// This is raised on the source of the components.
/// </summary>
/// <param name="CloneUid"> The entity to clone the components to. </param>
/// <param name="Model"> The damage models this event should be raised on. </param>
[ByRefEvent]
public record struct DamageModelCloningEvent(EntityUid CloneUid, ImmutableArray<ProtoId<DamageModelPrototype>> Model);
