using Content.Shared.Trigger.Components.Triggers;
using Robust.Shared.GameStates;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// Status effect with that component will activate trigger on status effect entity upon being removed.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(TriggerOnStatusEffectSystem))]
public sealed partial class TriggerOnRemoveStatusEffectComponent : BaseTriggerOnXComponent;
