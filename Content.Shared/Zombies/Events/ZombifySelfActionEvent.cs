using Content.Shared.Actions;

namespace Content.Shared.Zombies.Events;

/// <summary>
/// Event raised when a player zombifies themselves using the "turn" action
/// </summary>
public sealed partial class ZombifySelfActionEvent : InstantActionEvent;
