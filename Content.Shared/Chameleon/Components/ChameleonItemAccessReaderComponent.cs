using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Chameleon.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Chameleon.Components;

/// <summary>
/// Copies AccessReader accesses of mimicked items to act like the original.
/// Has the option to also add secret accesses only viewable through a diagonistic HUD.
/// Requires <see cref="ChameleonItemComponent"/> and <see cref="AccessReaderComponent"/>
/// </summary>

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemAccessReaderComponent : Component
{
    /// <summary>
    /// If true, only copies access once.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool OneTime = false;

    /// <summary>
    /// Whether access has been copied
    /// </summary>
    [AutoNetworkedField]
    public bool Copied = false;

    /// <summary>
    /// Additional access secretly applied to an entity in addition to access that it chameleons
    /// </summary>
    [DataField]
    public List<HashSet<ProtoId<AccessLevelPrototype>>>? RetainedAccess = new();
}
