using Content.Shared.Trigger.Components.Triggers;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// Status effect with that component will activate trigger on status effect entity upon being removed.
/// </summary>
[RegisterComponent, AutoGenerateComponentState]
[Access(typeof(TriggerOnRemoveStatusEffectSystem))]
public sealed partial class TriggerOnRemoveStatusEffectComponent : BaseTriggerOnXComponent;
