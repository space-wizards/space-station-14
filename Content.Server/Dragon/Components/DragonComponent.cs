using Robust.Shared.Audio;

namespace Content.Server.Dragon;

[RegisterComponent]
public sealed partial class DragonComponent : Component
{
    [DataField]
    public SoundSpecifier? SoundDeath = new SoundPathSpecifier("/Audio/Animals/space_dragon_roar.ogg");

    [DataField]
    public SoundSpecifier? SoundRoar =
        new SoundPathSpecifier("/Audio/Animals/space_dragon_roar.ogg")
        {
            Params = AudioParams.Default.AddVolume(3f),
        };
}
