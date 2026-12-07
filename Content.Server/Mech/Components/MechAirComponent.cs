using Content.Server.Mech.Systems;
using Content.Shared.Atmos;

namespace Content.Server.Mech.Components;

[RegisterComponent]
[Access(typeof(ServerMechSystem))]
public sealed partial class MechAirComponent : Component
{
    //TODO: this doesn't support a tank implant for mechs or anything like that
    [DataField]
    public GasMixture Air = new (GasMixVolume);

    public const float GasMixVolume = 70f;
}
