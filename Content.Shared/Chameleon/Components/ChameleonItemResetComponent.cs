using Content.Shared.Chameleon.Systems;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Chameleon.Components;

/// <summary>
/// When "Using" this chameleon item, reset it to a specified Entity Prototype.
/// Requires <see cref="ChameleonItemComponent"/>
/// </summary>

[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemResetComponent : Component
{
    /// <summary>
    /// Item to reset to
    /// </summary>
    [DataField(required: true)]
    public EntProtoId ResetTarget;

    /// <summary>
    /// Sound to play on reset
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound = null;
}
