using Robust.Shared.Serialization;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.GameStates;

namespace Content.Shared.Paper;

/// <summary>
///     Set of required information to draw a stamp / signature in UIs, where
///     representing the state of the stamp at the point in time
///     when it was applied to a paper. These fields mirror the
///     equivalent in the component.
///
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public partial struct StampDisplayInfo
{
    StampDisplayInfo(string s)
    {
        StampedName = s;
    }

    /// <summary>
    ///  This is a essentially a LocId when <see cref="Signature"/> is false, and just a regular string otherwise.
    /// </summary>
    [DataField("stampedName")]
    public string StampedName;

    [DataField("stampedColor")]
    public Color StampedColor;

    [DataField]
    public bool Border = true;

    /// <summary>
    /// If this field is true, then it is a signature, which means that it'll render with a different font and not use localized strings.
    /// </summary>
    [DataField]
    public bool Signature;

    /// <summary>
    /// If true, then this signature / stamp was faked.
    /// </summary>
    [DataField]
    public bool Fake = false;

    /// <summary>
    /// Protection level to set the paper to upon stamping / signing.
    /// </summary>
    [DataField]
    public PaperLockStatus? LockLevel = PaperLockStatus.Protected;
};

[RegisterComponent, NetworkedComponent]
public sealed partial class StampComponent : Component
{
    /// <summary>
    ///     The loc string name that will be stamped to the piece of paper on examine.
    /// </summary>
    [DataField("stampedName")]
    public string StampedName { get; set; } = "stamp-component-stamped-name-default";

    /// <summary>
    ///     The sprite state of the stamp to display on the paper from paper Sprite path.
    /// </summary>
    [DataField("stampState")]
    public string StampState { get; set; } = "paper_stamp-generic";

    /// <summary>
    /// The color of the ink used by the stamp in UIs
    /// </summary>
    [DataField("stampedColor")]
    public Color StampedColor = Color.FromHex("#BB3232");

    /// <summary>
    /// The sound when stamp stamped
    /// </summary>
    [DataField("sound")]
    public SoundSpecifier? Sound = null;

    /// <summary>
    /// Wether a border is rendered around the stamp's name
    /// </summary>
    [DataField]
    public bool Border = true;

    /// <summary>
    /// When true, allows modifying the <see cref="StampedName"/> if <s cref="Signature"/> is true.
    /// </summary>
    [DataField]
    public bool Customize = false;

    /// <summary>
    /// Maximum length of the name field when customizable.
    /// </summary>
    [DataField]
    public int MaxNameLength = 30;

    /// <summary>
    /// Wether this does signing instead of stamping; changes the font that is used, the examine of signed items, etc.
    /// </summary>
    [DataField]
    public bool Signature = false;

    /// <summary>
    /// If greater than 0, then a doafter will be used for the signing action
    /// </summary>
    [DataField]
    public TimeSpan DoAfterLength = TimeSpan.Zero;

    /// <summary>
    /// If non-null, then this will displayed once the doafter begins (if it does begin, that is)
    /// </summary>
    [DataField]
    public LocId? DoAfterPopupSelf;

    /// <summary>
    /// Same as DoAfterPopupSelf but shown to others.
    /// </summary>
    [DataField]
    public LocId? DoAfterPopupOthers;
}

[Serializable, NetSerializable]
public sealed class StampComponentState(string name) : IComponentState
{
    public string Name = name;
}
