using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Salvage.Fulton;

/// <summary>
/// Marks an entity as pending being fultoned.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class FultonedComponent : Component
{
    /// <summary>
    /// Effect entity to delete upon removing the component. Only matters clientside.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid Effect;

    [DataField]
    public EntityUid? Beacon;

    [DataField, AutoNetworkedField]
    public TimeSpan FultonDuration = TimeSpan.FromSeconds(45);

    /// <summary>
    /// When the fulton is travelling to the beacon.
    /// </summary>
    [DataField(customTypeSerializer:typeof(TimeOffsetSerializer)), AutoNetworkedField]
    [AutoPausedField]
    public TimeSpan NextFulton;

    [DataField, AutoNetworkedField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Items/Mining/fultext_launch.ogg");

    // Mainly for admemes.
    /// <summary>
    /// Can the fulton be removed.
    /// </summary>
    [DataField]
    public bool Removable = true;
}
