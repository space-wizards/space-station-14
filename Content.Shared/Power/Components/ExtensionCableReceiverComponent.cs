using Robust.Shared.GameStates;
using System.Numerics;

namespace Content.Shared.Power.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ExtensionCableReceiverComponent : Component
{
    /// <summary>
    /// <see cref="ExtensionCableProviderComponent"/> that is supplying power to this entity.
    /// </summary>
    [ViewVariables]
    public EntityUid? Provider;

    /// <summary>
    /// Relative position of Provider from this receiver
    /// </summary>
    [DataField, AutoNetworkedField]
    public Vector2 ProviderOffset;

    /// <summary>
    /// Is this entity ready to receive power.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Connectable = false;

    /// <summary>
    /// The max distance from a <see cref="ExtensionCableProviderComponent"/> that this can receive power from.
    /// </summary>
    [DataField]
    public int ReceptionRange = 3;

    /// <summary>
    /// List of client side extension cords, one for every tile of extension cord
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public List<EntityUid> ExtensionCordsEntity = new();

    /// <summary>
    /// prefix for extension cable textures
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public string ExtensionStatePrefix = "extensioncable_";
}

/// <summary>
/// Extensions cable texture names is ExtensionStatePrefix_ + number from this this enum
/// </summary>
public enum PathSegment
{
    None = 0,
    StartUp = 1,
    StartDown = 2,
    StartLeft = 3,
    StartRight = 4,

    BendDownLeft = 5,
    BendDownRight = 6,
    BendUpRight = 7,
    BendUpLeft = 8,
    Vertical = 9,
    Horizontal = 10
}
