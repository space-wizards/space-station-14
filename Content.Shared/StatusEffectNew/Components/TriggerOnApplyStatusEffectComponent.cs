using Content.Shared.Trigger.Components.Triggers;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// Status effect with that component will activate trigger on status effect entity upon being applied.
/// </summary>
[RegisterComponent, AutoGenerateComponentState]
[Access(typeof(TriggerOnApplyStatusEffectSystem))]
public sealed partial class TriggerOnApplyStatusEffectComponent : BaseTriggerOnXComponent;
