using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.StationCrew.Components;

/// <summary>
/// Entities with this role are designated as station crew. Marks all 'valuable' inhabitants of the station.
/// As this mind role is used for enforcing mechanics, it should mark any player that can logically contribute to
/// station operations / restoration in case of emergency / disaster.
/// </summary>
/// <remarks> This also includes station antagonists, such as traitors, but not nuclear operatives or dragons. </remarks>
[RegisterComponent, NetworkedComponent]
public sealed partial class StationCrewMindRoleComponent : BaseMindRoleComponent;
