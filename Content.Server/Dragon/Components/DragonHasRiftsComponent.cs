namespace Content.Server.Dragon;

[RegisterComponent]
public sealed partial class DragonHasRiftsComponent : Component
{
    [DataField]
    public EntityUid? ActionEntity;
}
