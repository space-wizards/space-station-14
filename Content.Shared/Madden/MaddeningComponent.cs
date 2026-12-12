using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.Madden;

/// <summary>
/// Used to mark entities that will "madden" players on pick-up - turn them into "maddened" DAGD antagonists when the item is picked up.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MaddeningComponent : Component
{
    [DataField]
    public string? AnnouncementText;

    [DataField]
    public string? AnnouncementSender;

    [DataField]
    public SoundSpecifier Stinger = new SoundPathSpecifier("/Audio/Ambience/ambidanger2.ogg");

    [ViewVariables, AutoNetworkedField]
    public EntityUid? MaddenedEntity;
}
