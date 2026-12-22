using Content.Shared.Humanoid;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Body;

/// <summary>
/// Appearance system Keys used by the VisualBodySystem
/// It is added to the organ appearance date.
/// </summary>
[Serializable, NetSerializable]
public enum VisualOrganKeys
{
    /// <summary>
    /// Nullable <see cref="NetEntity"/> of the body entity.
    /// </summary>
    Body,
    /// <summary>
    /// Enum layer of the organ.
    /// </summary>
    Layer,
    /// <summary>
    /// PrototypeLayerData of the organ.
    /// </summary>
    Sprite,
    /// <summary>
    /// Displacement of the organ sprite.
    /// </summary>
    Displacement,
    /// <summary>
    /// <see cref="List{Marking}"/> of the bodies markings.
    /// </summary>
    Markings,
    /// <summary>
    /// <see cref="List{Marking}"/>  of the markings which will be added if the censorship settings are on
    /// </summary>
    CensorMarkings,
    /// <summary>
    /// <see cref="Dictionary{TKey,TValue}"/> for grouping <see cref="ProtoId{DisplacementDataPrototype}"/> by  <see cref="HumanoidVisualLayers"/> .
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
