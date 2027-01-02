using Content.Shared.EntityConditions;
using Content.Shared.Localizations;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Applies the effect of an <see cref="EntityEffectPrototype"/>.
/// It's also able to specify variables for
/// </summary>
public sealed partial class TemplateEffect : EntityEffectBase<TemplateEffect>
{
    public const string ProtoFieldName = "proto";
    public const string EffectsFieldName = "effects";
    public const string ConditionsFieldName = "conditions";
    public const string VariablesFieldName = "variables";

    public TemplateEffect(ProtoId<EntityEffectTemplatePrototype> proto)
    {
        Proto = proto;
    }

    public TemplateEffect(EntityEffect[] effects)
    {
        Effects = effects;
    }

    /// <summary>
    /// The effect prototype to use.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<EntityEffectTemplatePrototype> Proto;

    /// <summary>
    /// If variables are specified, the prototype's effects and conditions are cloned
    /// and all variables names inside are replaced.
    /// </summary>
    [ViewVariables]
    public EntityEffect[]? Effects;

    [ViewVariables]
    public EntityCondition[]? VariableConditions;

    private List<string> _conditions = new();
    private List<string> _effects = new();

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        var proto = prototype.Index(Proto);
        if (proto.GuidebookText is {} key)
            return Loc.GetString(key, ("chance", Probability));

        var effects = Effects ?? proto.Effects;
        _effects.Clear();
        foreach (var effect in effects)
        {
            if (effect.EntityEffectGuidebookText(prototype, entSys) is not {} text)
                continue;

            // basically GuidebookReagentEffectDescription but independent of reagents and no linq
            _conditions.Clear();
            if (effect.Conditions is {} conditions)
            {
                foreach (var condition in conditions)
                {
                    _conditions.Add(condition.EntityConditionGuidebookText(prototype));
                }
            }

            var desc = Loc.GetString("guidebook-nested-effect-description",
                ("effect", text),
                ("chance", effect.Probability),
                ("conditionCount", _conditions.Count),
                ("conditions", ContentLocalizationManager.FormatList(_conditions)));
            _effects.Add(desc);
        }

        return _effects.Count == 0 ? null : string.Join("\n", _effects);
    }
}

/// <summary>
/// Handles <see cref="NestedEffect"/>.
/// </summary>
public sealed partial class TemplateEffectSystem : EntityEffectSystem<TransformComponent, TemplateEffect>
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedEntityConditionsSystem _condition = default!;

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<TemplateEffect> args)
    {
        if (args.Effect.Effects != null && _condition.TryConditions(ent.Owner, args.Effect.VariableConditions))
            _effects.TryApplyEffects(ent.Owner, args.Effect.Effects, args.Scale, args.User);
    }
}
