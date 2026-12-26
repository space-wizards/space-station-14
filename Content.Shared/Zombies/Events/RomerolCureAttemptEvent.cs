namespace Content.Shared.Zombies.Events;

/// <summary>
/// Raised on an entity when it is attempted to be cured of a romerol infection.
/// </summary>
[ByRefEvent]
public record struct RomerolCureAttemptEvent()
{
    /// <summary>
    /// Whether the entity can be cured.
    /// </summary>
    public bool CanBeCured = true;
}
