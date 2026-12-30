namespace Content.Shared.Strip.Components;

/// <summary>
/// Raised on a <see cref="StrippableComponent"/> entity when someone starts trying to strip (remove) an item
/// from it.
/// </summary>
/// <param name="User">The entity attempting the strip.</param>
/// <param name="Item">The item being stripped.</param>
/// <param name="SlotOrHandName">Name of the inventory slot or hand the item is in.</param>
/// <param name="IsHand">True if the item is being stripped from a hand, false if from an inventory slot.</param>
[ByRefEvent]
public readonly record struct StripItemAttemptedEvent(EntityUid User, EntityUid Item, string SlotOrHandName, bool IsHand);
