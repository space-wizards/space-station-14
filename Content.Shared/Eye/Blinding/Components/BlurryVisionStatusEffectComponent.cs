using Content.Shared.Eye.Blinding.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared.Eye.Blinding.Components;

/// <summary>
/// Status effect component that applies blurry vision to the target entity, while status effect is on the entity.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(BlurryVisionStatusEffectSystem))]
public sealed partial class BlurryVisionStatusEffectComponent : Component
{
    /// <summary>
    /// Amount of "blurring". Also modifies examine ranges.
    /// </summary>
    [DataField(required: true)]
    public float Blur;

    /// <summary>
    /// Exponent that controls the magnitude of the effect
    /// </summary>
    [DataField(required: true)]
    public float CorrectionPower;
}
