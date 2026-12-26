namespace Content.Shared.Zombies.Events;

/// <summary>
/// Event that is broadcast whenever an entity is zombified.
/// Used by the zombie gamemode to track total infections.
/// </summary>
[ByRefEvent]
public readonly struct EntityZombifiedEvent(EntityUid target)
{
    /// <summary>
    /// The entity that was zombified.
    /// </summary>
    public readonly EntityUid Target = target;
};
