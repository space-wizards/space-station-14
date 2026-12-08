using Content.Shared.Cloning;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Changeling.Components;

/// <summary>
/// A component that - despite being named after changelings - allows non-changelings and changelings alike to shapeshift - it also allows shapeshifting status effects because it keeps track of a stack of transformations.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingTransformedComponent : Component
{
    [DataField, AutoNetworkedField]
    public string CurrentKey = "";

    [DataField, AutoNetworkedField]
    public int CurrentPriority = 0;
    /// <summary>
    /// Caches the entity's current highest-priority transformation
    /// </summary>
    [DataField]
    public EntityUid? CurrentTransformation;

    /// <summary>
    /// Contains all current transformation effects applied to the entity.
    /// </summary>
    [DataField]
    public List<(EntityUid ent, string key, int priority)> Transformations = new();

    /// <summary>
    /// The cloning settings to use when cloning a transformation that will be sent to a paused map
    /// </summary>
    [DataField]
    public ProtoId<CloningSettingsPrototype> IdentityCloningSettings = "ChangelingCloningSettings";

    /// <summary>
    /// Transformation key reserved for the entity's original identity.
    /// </summary>
    public static readonly string OriginalKey = "original";
}
