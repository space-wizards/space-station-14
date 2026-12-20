namespace Content.Server.Rockhill;

[RegisterComponent]
public sealed partial class RockhillSneakComponent : Component
{
    [DataField] public int Skill;
    public EntityUid? Action;
    public bool Active;
    public bool Hidden;
    public TimeSpan NextCheck;
    public TimeSpan RevealUntil;
}
