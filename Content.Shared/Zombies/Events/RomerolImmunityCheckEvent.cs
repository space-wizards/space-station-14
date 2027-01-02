namespace Content.Shared.Zombies.Events;

/// <summary>
/// Raised on an entity to check if they're immune to the romerol virus.
/// </summary>
[ByRefEvent]
public record struct RomerolImmunityCheckEvent
{
    /// <summary>
    /// Whether the entity is immune.
    /// </summary>
    public bool IsImmune;
}
