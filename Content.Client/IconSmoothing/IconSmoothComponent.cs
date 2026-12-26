namespace Content.Client.IconSmoothing;

/// <summary>
///     Makes sprites of other grid-aligned entities like us connect.
/// </summary>
/// <remarks>
///     The system is based on Baystation12's smoothwalling, and thus will work with those.
///     To use, set <c>base</c> equal to the prefix of the corner states in the sprite base RSI.
///     Any objects with the same <c>key</c> will connect.
/// </remarks>
[RegisterComponent]
[Access(typeof(IconSmoothSystem))]
public sealed partial class IconSmoothComponent : Component
{
    [ViewVariables]
    internal bool UpdateQueued;

    [DataField]
    public bool Enabled = true;

    /// <summary>
    /// A string whitelist which is checked against an <see cref="ISpriteSmoothState.Mask"/>
    /// If the mask contains this key, then that mask can smooth with this entity.
    /// </summary>
    [DataField(required: true)]
    public string Key { get; private set; }

    /// <summary>
    /// If true, the direction this entity is facing gets appended to its <see cref="Key"/>,
    /// so that an <see cref="ISpriteSmoothState"/> can tell how its neighbors are rotated.
    /// </summary>
    [DataField]
    public bool Directional { get; private set; }

    /// <summary>
    /// Array of <see cref="ISpriteSmoothState"/> which each apply custom smoothing for individual sprite layers.
    /// </summary>
    [DataField]
    public ISpriteSmoothState[] States { get; private set; } = [];
}
