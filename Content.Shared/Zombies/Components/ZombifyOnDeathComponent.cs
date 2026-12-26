namespace Content.Shared.Zombies.Components;

/// <summary>
/// Entities with this component zombify on death.
/// </summary>
[RegisterComponent]
public sealed partial class ZombifyOnDeathComponent : Component; // TODO: Should probably be networked. But rn everything zombie is in server.
