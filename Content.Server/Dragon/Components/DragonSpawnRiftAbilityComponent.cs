using Content.Shared.Chemistry.Components;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.NPC.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;


namespace Content.Server.Dragon;

/// <summary>
/// Allows a changeling to gib their current body and escape as a head slug.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class DragonSpawnRiftAbilityComponent : Component
{
    /// <summary>
    /// If we have active rifts.
    /// </summary>
    [DataField]
    public List<EntityUid> Rifts = new();

    /// <summary>
    /// When any rift is destroyed how long is the dragon weakened for
    /// </summary>
    [DataField]
    public TimeSpan WeakenedDuration = TimeSpan.FromSeconds(120f);

    /// <summary>
    /// How much the dragons movement slows while weakened
    /// </summary>
    [DataField]
    public float WeakenedSlowdown = 0.5f;

    [DataField]
    public EntProtoId RiftPrototype = "CarpRift";

    [DataField]
    public int MaximumRifts = 3;

    /// <summary>
    /// The table of entities to consider for spawning. One will be picked every spawn.
    /// </summary>
    [DataField]
    public EntityTableSelector? Spawn;

    /// <summary>
    /// How long it takes for a new spawn to be added.
    /// </summary>
    [DataField]
    public TimeSpan SpawnCooldown = TimeSpan.FromSeconds(30f);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan TimeToSpawnNextRiftBy = TimeSpan.Zero;

    [DataField]
    public TimeSpan TimeToPlaceRift = TimeSpan.FromSeconds(300f);

    [DataField]
    public TimeSpan TimeToFinishRift = TimeSpan.FromSeconds(300f);

    /// <summary>
    /// NPC faction to re-add after being zombified.
    /// Prevents zombie dragon from being attacked by its own carp.
    /// </summary>
    [DataField]
    public ProtoId<NpcFactionPrototype> Faction = "Dragon";

    /// <summary>
    /// The smoke to spawn upon rift timeout death.
    /// </summary>
    [DataField]
    public EntProtoId SmokePrototype = "BloodSmoke";

    /// <summary>
    /// The solution to place into the smoke (mostly just needed for color)
    /// </summary>
    [DataField]
    public Solution SmokeSolution = new([new("Blood", 1)]);

    [DataField]
    public SoundSpecifier AnnouncementSound = new SoundPathSpecifier("/Audio/Misc/notice1.ogg");
}

