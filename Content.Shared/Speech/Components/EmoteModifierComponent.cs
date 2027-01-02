using Content.Shared.Chat.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Speech.Components;

/// <summary>
/// Modifies emotes with the given categories or ID.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class EmoteModifierComponent : Component
{
    /// <summary>
    /// IDs of which specific emotes are modified by this component.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<EmotePrototype>, ProtoId<EmoteSoundsPrototype>> ModifiesEmotes = [];
}
