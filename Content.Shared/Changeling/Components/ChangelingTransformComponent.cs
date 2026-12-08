using Content.Shared.Changeling.Systems;
using Content.Shared.Cloning;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Changeling.Components;

/// <summary>
/// The component containing information about Changelings Transformation action
/// Like how long their windup is, the sounds as well as the Target Cloning settings for changing between identities
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ChangelingTransformSystem))]
public sealed partial class ChangelingTransformComponent : Component
{
    /// <summary>
    /// The action Prototype for Transforming
    /// </summary>
    [DataField]
    public EntProtoId? ChangelingTransformAction = "ActionChangelingTransform";

    /// <summary>
    /// The Action Entity for transforming associated with this Component
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? ChangelingTransformActionEntity;

    /// <summary>
    /// Time it takes to Transform
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan TransformWindup = TimeSpan.FromSeconds(4f);

    /// <summary>
    /// The noise used when attempting to transform
    /// </summary>
    [DataField, AutoNetworkedField]
    public SoundSpecifier? TransformAttemptNoise = new SoundCollectionSpecifier("ChangelingTransformAttempt", AudioParams.Default.WithMaxDistance(6)); // 6 distance due to the default 15 being hearable all the way across PVS. Changeling is meant to be stealthy. 6 still allows the sound to be hearable, but not across an entire department.

    /// <summary>
    /// The currently active transform in the world
    /// </summary>
    [DataField]
    public EntityUid? CurrentTransformSound;

    /// <summary>
    /// The cloning settings passed to the CloningSystem, contains a list of all components to copy or have handled by their
    /// respective systems.
    /// </summary>
    public ProtoId<CloningSettingsPrototype> TransformCloningSettings = "ChangelingCloningSettings";

    /// <summary>
    /// If true, then the changeling can manually drop identities. If false, then whenever they transform, the changeling will drop their former identity.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ManualDrop = true;

    /// <summary>
    /// Examine text to show when the changeling is currently transforming.
    /// </summary>
    [DataField]
    public LocId? TransformExamine = "changeling-transform-doafter";

    /// <summary>
    /// Controls how prioritized the changeling's transformation is regarding to other things such as a DNA sting.
    /// </summary>
    [DataField]
    public int TransformationIdentityPriority = 10;

    public override bool SendOnlyToOwner => true;
}

