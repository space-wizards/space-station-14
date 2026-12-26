using Content.Shared.Mobs;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.GameStates;

namespace Content.Shared.Damage.Components;

/// <summary>
/// Passively damages the entity on a specified interval.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class PassiveDamageComponent : Component
{
    /// <summary>
    /// The entity's states that passive damage will apply in
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<MobState> AllowedStates = [];

    /// <summary>
    /// The damage multiplier for each state.
    /// </summary>
    /// <example> Zombie infection deals 10x the damage when the victim is critical.</example>
    [DataField]
    public Dictionary<MobState, float> StateMultipliers = [];

    /// <summary>
    /// Damage / Healing per interval dealt to the entity every interval
    /// Positive numbers equal damage, negative numbers equal healing.
    /// </summary>
    [DataField, AutoNetworkedField]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// Delay between damage events in seconds.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The next time the damage should occur at.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextDamage;

    /// <summary>
    /// The initial delay before the passive damage/healing starts to affect the entity.
    /// If this is higher than <see cref="Interval"/>, it will IGNORE the other value.
    /// </summary>
    /// <example> If Interval is set to 1, and this is set to 5, the next tick will be in 5 seconds. </example>
    [DataField]
    public TimeSpan InitialDelay;

    /// <summary>
    /// How long to pause the passive health change after damage has been taken.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan IntervalHaltOnDamageTaken;
}
