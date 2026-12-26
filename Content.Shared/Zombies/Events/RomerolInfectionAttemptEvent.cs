namespace Content.Shared.Zombies.Events;

/// <summary>
/// This event checks whether an entity can get infected by a romerol outbreak.
/// </summary>
[ByRefEvent]
public record struct RomerolInfectionAttemptEvent()
{
    /// <summary>
    /// Whether the entity can be infected.
    /// </summary>
    public bool CanBeInfected = true;
}
