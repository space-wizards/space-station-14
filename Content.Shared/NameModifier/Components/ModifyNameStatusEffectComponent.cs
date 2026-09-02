using Content.Shared.NameModifier.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared.NameModifier.Components;

/// <summary>
/// Adds a name modifier to an entity afflicted by the status effect, and removes it when recovered.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ModifyWearerNameSystem))]
public sealed partial class ModifyNameStatusEffectComponent : Component
{
    /// <summary>
    /// The localization ID of the text to be used as the modifier.
    /// The base name will be passed in as <c>$baseName</c>
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId LocId = string.Empty;

    /// <summary>
    /// Priority of the modifier. See <see cref="EntitySystems.RefreshNameModifiersEvent"/> for more information.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Priority;
}
