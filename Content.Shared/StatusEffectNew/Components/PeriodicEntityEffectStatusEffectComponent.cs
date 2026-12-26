using Content.Shared.EntityEffects;
using Robust.Shared.GameStates;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// This status effect will periodically cause entity effects on an entity
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class PeriodicEntityEffectStatusEffectComponent : Component
{
    /// <summary>
    /// List of entity effects to apply to the target when this action is performed.
    /// </summary>
    [DataField(required: true)]
    public EntityEffect[]? Effects;

    /// <summary>
    /// The interval between each entity effect trigger.
    /// </summary>
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The chance for the entity effect to happen per trigger.
    /// </summary>
    [DataField]
    public float Chance = 1f;

    /// <summary>
    /// When the next entity effect is triggered.
    /// </summary>
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan NextEffect;

    /// <summary>
    /// The initial delay that is added to <see cref="NextEffect"/> upon initialization.
    /// If this is higher than <see cref="Interval"/>, it will IGNORE the other value.
    /// </summary>
    /// <example> If Interval is set to 1, and this is set to 5, the next tick will be in 5 seconds. </example>
    [DataField]
    public TimeSpan InitialDelay;
}
