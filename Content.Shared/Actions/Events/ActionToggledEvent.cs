namespace Content.Shared.Actions.Events;

/// <summary>
/// Raised on an action when it gets toggled.
/// Not to be confused with <see cref="ToggleActionEvent"/>, which is responsible for toggling other components via using an action.
/// </summary>
[ByRefEvent]
public record struct ActionToggledEvent(bool Activated);
