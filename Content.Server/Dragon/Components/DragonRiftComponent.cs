using Content.Shared.Dragon;
using Content.Shared.EntityTable.EntitySelectors;
using Robust.Shared.Audio;

namespace Content.Server.Dragon;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class DragonRiftComponent : SharedDragonRiftComponent
{
    /// <summary>
    /// Dragon that spawned this rift.
    /// </summary>
    [DataField]
    public EntityUid? Dragon;

    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan FinishTime = TimeSpan.Zero;

    [DataField]
    public float TimeToFinish = 300f;

    /// <summary>
    /// Accumulation of the spawn timer.
    /// </summary>
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan NextSpawn = TimeSpan.Zero;

    /// <summary>
    /// How long it takes for a new spawn to be added.
    /// </summary>
    [DataField]
    public float SpawnCooldown = 30f;

    /// <summary>
    /// The table of entities to consider for spawning. One will be picked every spawn.
    /// </summary>
    [DataField]
    public EntityTableSelector? Spawn;

    [DataField]
    public SoundSpecifier AnnouncementSound = new SoundPathSpecifier("/Audio/Misc/notice1.ogg");
}
