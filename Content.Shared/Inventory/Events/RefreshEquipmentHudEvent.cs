namespace Content.Shared.Inventory.Events;

[ByRefEvent]
public record struct RefreshEquipmentHudEvent<T>(SlotFlags TargetSlots) : IInventoryRelayEvent
    where T : IComponent, IEquipmentHudComponent
{
    public SlotFlags TargetSlots { get; } = TargetSlots;
    public bool Active = false;
    public List<T> Components = new();
}

/// <summary>
/// Marker interface for components that apply some hud on equip.
/// Required for <see cref="RefreshEquipmentHudEvent{T}"/>.
/// </summary>
public interface IEquipmentHudComponent;
