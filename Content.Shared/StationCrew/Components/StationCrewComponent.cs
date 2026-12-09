namespace Content.Shared.StationCrew.Components;

/// <summary>
/// Entities with this component are designated as station crew.
/// </summary>
/// <remarks>This also includes station antagonists, such as traitors, but not nuclear operatives or dragons.</remarks>
[RegisterComponent]
public sealed partial class StationCrewComponent : Component;
