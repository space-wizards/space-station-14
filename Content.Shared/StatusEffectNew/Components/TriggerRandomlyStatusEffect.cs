using Content.Shared.Trigger.Components.Triggers;
using Content.Shared.StatusEffectNew.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// Status effect with that component will cause status effect to entity periodically.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(CauseRandomlyStatusEffectSystem))]
public sealed partial class CauseRandomlyStatusEffectComponent : Component
{
    /// <summary>
    /// Defenition of status random status effect.
    /// </summary>
    [DataDefinition]
    public partial struct RandomEffectEntry
    {
        /// <summary>
        /// Status effect proto Id.
        /// </summary>
        [DataField(required: true)]
        public EntProtoId Effect;

        /// <summary>
        /// Effect duration.
        /// </summary>
        [DataField(required: true)]
        public TimeSpan Duration;

        /// <summary>
        /// Probability to apply effect at update.
        /// </summary>
        [DataField("prob")]
        public float Probability = 1f;
    }

    /// <summary>
    /// Status effects list to cause.
    /// </summary>
    [DataField(required: true)]
    public RandomEffectEntry[] Effects;

    /// <summary>
    /// Jitter of trigger interval (ex 0.8 - 1.2 of BaseInterval for 0.2).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float IntervalJitter = 0.2f;

    [DataField, AutoNetworkedField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextUpdate;
}
