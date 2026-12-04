using Content.Server.NPC.Systems;

namespace Content.Server.NPC.Queries.Queries;

/// <summary>
/// Returns nearby entities considered hostile from <see cref="FactionSystem"/>
/// </summary>
public sealed partial class NearbyHostilesQuery : UtilityQuery
{
    /// <summary>
    /// Set this to 'true' for the hostiles query to disregard <see cref="Content.Shared.NPC.Components.FactionExceptionComponent.Ignored"/>
    /// (attacking all mobs of hostile factions, even if they're "ignored")
    /// </summary>
    [DataField("noFactionExceptions", required: false)]
    public bool NoFactionExceptions = false;
}
