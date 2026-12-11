using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.StationCrew.Components;

/// <summary>
/// Entities with this role are designated as station crew. Marks all 'valuable' inhabitants of the station.
/// </summary>
/// <remarks> This also includes station antagonists, such as traitors, but not nuclear operatives or dragons. </remarks>
[RegisterComponent, NetworkedComponent]
public sealed partial class StationCrewMindRoleComponent : BaseMindRoleComponent;
