namespace Content.Server.Procedural;

/// <summary>
/// Grid that has dungeons generating on it. It can't split and NPCs on it can't wake up until they're done.
/// </summary>
[RegisterComponent, UnsavedComponent]
public sealed partial class GeneratingDungeonComponent : Component
{
    /// <summary>
    /// Jobs still running on this grid.
    /// </summary>
    [ViewVariables]
    public int Jobs;
}
