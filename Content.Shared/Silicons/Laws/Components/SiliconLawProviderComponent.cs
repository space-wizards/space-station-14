using Content.Shared.Audio;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Silicons.Laws.Components;

/// <summary>
/// This is used for an entity which grants laws to a <see cref="SiliconLawBoundComponent"/>
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), Access(typeof(SharedSiliconLawSystem))]
public sealed partial class SiliconLawProviderComponent : Component
{
    /// <summary>
    /// The id of the lawset that is being provided.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<SiliconLawsetPrototype> Laws = string.Empty;

    /// <summary>
    /// Lawset created from the prototype id.
    /// Cached when getting laws and modified during an ion storm event and when emagged.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public SiliconLawset Lawset = new ();

    /// <summary>
    /// The sound that plays for the Silicon player
    /// when the law change is processed for the provider.
    /// </summary>
    [DataField]
    [AllowStereo]
    public SoundSpecifier? LawUploadSound = new SoundPathSpecifier("/Audio/Misc/cryo_warning.ogg");

    /// <summary>
    /// Whether this silicon is subverted by an ion storm or emag.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Subverted = false;

    /// <summary>
    /// Whether this law provider may be uploaded to a subverted silicon without an emagged law board.
    /// </summary>
    [DataField]
    public bool AllowSubvertedUpload;


    /// <summary>
    /// External lawsets that should be linked when this is set.
    /// </summary>
    [DataField]
    public HashSet<EntityUid> ExternalLawsets = new();

    // Prevent cheat clients from seeing the laws of other players.
    public override bool SendOnlyToOwner => true;
}
