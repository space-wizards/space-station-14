using Content.Shared.Chameleon.Systems;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;
using Robust.Shared.GameStates;

namespace Content.Shared.Chameleon.Components;

/// <summary>
///     Acts the same as the WhitelistChameleon Tag in allowing entities to be recognised as chameleonable
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class WhitelistChameleonComponent : Component
{
    /// <summary>
    /// Whether this entity can be chameleoned.
    /// </summary>
    [DataField]
    public bool Valid = true;

    /// <summary>
    /// List of supplementary tags to specify what chameleon lists this entity should appear in.
    /// </summary>
    [DataField, ViewVariables, AutoNetworkedField]
    public List<ProtoId<TagPrototype>>? Tags;
}
