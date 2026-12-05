using Content.Shared.Power.Components;

namespace Content.Shared.PowerCell;

/// <summary>
/// Raised directed on an entity when its active power cell has no more charge to supply.
/// </summary>
[ByRefEvent]
public readonly record struct PowerCellSlotEmptyEvent;

/// <summary>
/// Raised directed at an entity with a power cell slot when a power cell is ejected/inserted.
/// </summary>
[ByRefEvent]
public record struct PowerCellChangedEvent(bool Ejected);

/// <summary>
/// Raised on a power cell slot when its contained battery changes state.
/// </summary>
[ByRefEvent]
public record struct PowerCellSlotBatteryStateChangedEvent(BatteryState OldState, BatteryState NewState);
