using Robust.Shared.Serialization;

namespace Content.Shared.Body;

[Serializable, NetSerializable]
/// Appearance system Keys used by the VisualBodySystem
/// It is added to the organ appearance date.
public enum VisualOrganKeys
{
    /// <summary>
    /// NetEntity? of the body
    /// </summary>
    Body,
    /// <summary>
    /// Enum layer of the organ
    /// </summary>
    Layer,
    /// <summary>
    /// PrototypeLayerData of the organ
    /// </summary>
    Sprite,
    /// <summary>
    /// Displacement of the organ sprite
    /// </summary>

    Displacement,
    /// <summary>
    /// List<Marking> of the bodies markings
    /// </summary>
    Markings,
    /// <summary>
    /// List<Marking> of the markings which will be added if the censorship settings are on
    /// </summary>
    CensorMarkings,
    /// <summary>
    /// HashSet<HumanoidVisualLayers>, marking layers to be hidden
    /// </summary>
    HiddenLayers,
    /// <summary>
    /// Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>>
    /// Displacement of each marking layer.
    /// </summary>
    MarkingsDisplacement,
    /// <summary>
    /// bool
    /// Will reload the appearance of the entity
    /// Should only be true on the client
    /// </summary>
    ForceUpdate,
}
