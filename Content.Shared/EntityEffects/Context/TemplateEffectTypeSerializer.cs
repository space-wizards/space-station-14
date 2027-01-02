using Content.Shared.EntityConditions;
using Content.Shared.EntityEffects.Effects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared.EntityEffects.Context;

/// <summary>
/// Initializes variables in <see cref="NestedEffect"/>s.
/// </summary>
[TypeSerializer]
public sealed partial class TemplateEffectTypeSerializer : ITypeSerializer<TemplateEffect, MappingDataNode>
{
    [Dependency] private EntityEffectContextManager _contextMan = default!;

    public ValidationNode Validate(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        throw new NotImplementedException();
    }

    public TemplateEffect Read(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<TemplateEffect>? instanceProvider = null)
    {
        // Already serialized effects that were initialized from the variables
        // This is done because variables aren't stored anywhere.
        if (node.TryGetValue(TemplateEffect.EffectsFieldName, out var effectsNode))
        {
            var effects = serializationManager.Read<EntityEffect[]>(effectsNode, notNullableOverride: true);
            var effect = new TemplateEffect(effects);
            if (node.TryGetValue(TemplateEffect.ConditionsFieldName, out var conditionsNode))
                effect.Conditions = serializationManager.Read<EntityCondition[]>(conditionsNode, notNullableOverride: true);

            return effect;
        }

        if (!node.TryGetValue(TemplateEffect.ProtoFieldName, out var proto))
            throw new InvalidMappingException($"{nameof(TemplateEffect)} has to specify field '{TemplateEffect.ProtoFieldName}' or '{TemplateEffect.EffectsFieldName}'");

        if (!node.TryGetValue(TemplateEffect.VariablesFieldName, out var variablesNode))
            throw new InvalidMappingException($"{nameof(TemplateEffect)} must specify '{TemplateEffect.VariablesFieldName}' to apply to the template");

        // Handle replacing all effects with variables inside the context manager.
        return _contextMan.ReadWithVariables(
            serializationManager.Read<ProtoId<EntityEffectTemplatePrototype>>(proto),
            (MappingDataNode)variablesNode);
    }

    public DataNode Write(ISerializationManager serializationManager,
        TemplateEffect value,
        IDependencyCollection dependencies,
        bool alwaysWrite = false,
        ISerializationContext? context = null)
    {
        var dict = new Dictionary<string, DataNode>();
        if (value.Effects != null)
        {
            dict.Add(TemplateEffect.EffectsFieldName, serializationManager.WriteValue(value.Effects, notNullableOverride: true));
            if (value.Conditions != null)
                dict.Add(TemplateEffect.ConditionsFieldName, serializationManager.WriteValue(value.Conditions, notNullableOverride: true));
        }
        else
        {
            dict.Add(TemplateEffect.ProtoFieldName, new ValueDataNode(value.Proto.Id));
        }

        return new MappingDataNode(dict);
    }
}
