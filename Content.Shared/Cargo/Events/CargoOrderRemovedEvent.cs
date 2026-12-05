using Robust.Shared.Serialization;

namespace Content.Shared.Cargo.Events;

/// <summary>
///     Called on <see cref="CargoOrderData.AssignedEntity"> when an order is removed.
/// </summary>
[ByRefEvent]
public readonly record struct CargoOrderRemovedEvent(int OrderId);
