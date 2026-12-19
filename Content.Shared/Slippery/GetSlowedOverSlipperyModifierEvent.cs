using Content.Shared.Inventory;

namespace Content.Shared.Slippery;

[ByRefEvent]
public record struct GetSlowedOverSlipperyModifierEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots => ~SlotFlags.POCKET;

    public float SlowdownModifier = 1f;
}
