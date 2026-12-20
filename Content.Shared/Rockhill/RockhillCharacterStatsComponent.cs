using Robust.Shared.GameStates;

namespace Content.Shared.Rockhill;

/// <summary>Base attributes for a Rockhill character. Gameplay modifiers are not applied here.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class RockhillCharacterStatsComponent : Component
{
    [DataField, AutoNetworkedField] public int Strength = 10;
    [DataField, AutoNetworkedField] public int Perception = 10;
    [DataField, AutoNetworkedField] public int Intelligence = 10;
    [DataField, AutoNetworkedField] public int Constitution = 10;
    [DataField, AutoNetworkedField] public int Endurance = 10;
    [DataField, AutoNetworkedField] public int Speed = 10;
    [DataField, AutoNetworkedField] public int Fortune = 10;
    [AutoNetworkedField] public int Stamina = 100;
    [AutoNetworkedField] public int MaxStamina = 100;

    [AutoNetworkedField] public int Energy = 1000;
    [AutoNetworkedField] public int MaxEnergy = 1000;

    [AutoNetworkedField] public bool SneakConcealed;
    [AutoNetworkedField] public int SneakSkill;
    [AutoNetworkedField] public byte SneakOwnerOpacityPercent = 100;

    public override bool SendOnlyToOwner => true;
}
