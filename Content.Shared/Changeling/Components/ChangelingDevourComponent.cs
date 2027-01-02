using Content.Shared.Changeling.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Changeling.Components;

/// <summary>
/// Component responsible for Changelings Devour attack. Including the amount of damage
/// and how long it takes to devour someone
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ChangelingDevourSystem))]
public sealed partial class ChangelingDevourComponent : Component
{
    /// <summary>
    /// The action for devouring.
    /// </summary>
    [DataField]
    public EntProtoId? ChangelingDevourAction = "ActionChangelingDevour";

    /// <summary>
    /// The action entity associated with devouring.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? ChangelingDevourActionEntity;

    /// <summary>
    /// The whitelist of targets for devouring.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityWhitelist? Whitelist = new()
    {
        Components =
        [
            "MobState",
            "HumanoidProfile",
        ],
    };

    /// <summary>
    /// The sound to use during consumption of a victim.
    /// </summary>
    /// <remarks>
    /// 6 distance due to the default 15 being hearable all the way across PVS. Changeling is meant to be stealthy.
    /// 6 still allows the sound to be hearable, but not across an entire department.
    /// </remarks>
    [DataField, AutoNetworkedField]
    public SoundSpecifier? ConsumeNoise = new SoundCollectionSpecifier("ChangelingDevourConsume", AudioParams.Default.WithMaxDistance(6));

    /// <summary>
    /// The sound to use during the windup before consuming a victim.
    /// </summary>
    /// <remarks>
    /// 6 distance due to the default 15 being hearable all the way across PVS. Changeling is meant to be stealthy.
    /// 6 still allows the sound to be hearable, but not across an entire department.
    /// </remarks>
    [DataField, AutoNetworkedField]
    public SoundSpecifier? DevourWindupNoise = new SoundCollectionSpecifier("ChangelingDevourWindup", AudioParams.Default.WithMaxDistance(6));

    /// <summary>
    /// The windup time before the changeling begins to engage in devouring the identity of a target.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan DevourWindupTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The time it takes to consume someones identity.
    /// Starts after the windup.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan DevourConsumeTime = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The currently active devour sound in the world.
    /// </summary>
    [DataField]
    public EntityUid? CurrentDevourSound;

    /// <summary>
    /// The damage dealt after the windup finished and devouring started.
    /// </summary>
    [DataField, AutoNetworkedField]
    public DamageSpecifier WindupDamage = new()
    {
        DamageDict = new()
        {
            { "Slash", 15},
            { "Piercing", 15 },
        },
    };

    /// <summary>
    /// The damage dealt after the devouring is fully finished.
    /// </summary>
    [DataField, AutoNetworkedField]
    public DamageSpecifier DevourDamage = new()
    {
        DamageDict = new()
        {
            { "Slash", 60},
            { "Piercing", 60 },
            { "Caustic", 100 },
        },
    };

    /// <summary>
    /// Solution that will be spilled at the location of the devoured entity when finished.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Solution? DevourSpill = new([new("LivingTissue", 10)]);

    /// <summary>
    /// The list of protective damage types capable of preventing a devour if over the threshold.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<ProtoId<DamageTypePrototype>> ProtectiveDamageTypes = new()
    {
        "Slash",
        "Piercing",
        "Blunt",
    };

    /// <summary>
    /// The percentage of ANY brute damage resistance that will prevent devouring.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float DevourPreventionPercentageThreshold = 0.1f;

    /// <summary>
    /// DNA awarded for successfully devouring a new identity.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> DevourDnaReward = new()
    {
        { "ChangelingDNA", 10 }
    };

    /// <summary>
    /// What to show on examine while the changeling's devour is in the windup stage.
    /// </summary>
    [DataField]
    public LocId? WindupExamine = "changeling-devour-doafter-windup";

    /// <summary>
    /// What to show on examine while the changeling is currently devouring somebody.
    /// </summary>
    [DataField]
    public LocId? DevourExamine = "changeling-devour-doafter";

    /// <summary>
    /// Entity effects applied to the devourer after devouring
    /// </summary>
    [DataField]
    public EntityEffect[]? DevourEffects;
    public override bool SendOnlyToOwner => true;
}

/// <summary>
/// Event raised on the changeling and broadcast when a given changeling devours an entity.
/// </summary>
/// <param name="Changeling">The changeling devouring this entity.</param>
/// <param name="Devoured">The entity that was devoured.</param>
/// <param name="ObtainedIdentity">Whether the changeling is going to be given the target's identity after devouring.</param>
/// <param name="Unique">Whether the changeling has never had the identity of this target before.</param>
/// <param name="GrantedDna">Whether this devour has granted the changeling Dna.</param>
[ByRefEvent]
public record struct ChangelingDevouredEvent(EntityUid Changeling, EntityUid Devoured, bool ObtainedIdentity, bool Unique, bool GrantedDna);

/// <summary>
/// Event raised on an entity when devoured by a changeling.
/// </summary>
/// <param name="Changeling">The changeling devouring this entity.</param>
/// <param name="Devoured">The entity that was devoured.</param>
/// <param name="ObtainedIdentity">Whether the changeling is going to be given the target's identity after devouring.</param>
/// <param name="Unique">Whether the changeling has never had the identity of this target before.</param>
/// <param name="GrantedDna">Whether this devour has granted the changeling Dna.</param>
[ByRefEvent]
public record struct ChangelingGotDevouredEvent(EntityUid Changeling, EntityUid Devoured, bool ObtainedIdentity, bool Unique, bool GrantedDna);
