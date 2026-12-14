using System.Text;
using Content.Shared.EntityEffects.Effects;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared.EntityEffects.Context;

[TypeSerializer]
public sealed partial class SequenceEffectTypeSerializer : ITypeReader<SequenceEffect, MappingDataNode>
{
    public ValidationNode Validate(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {

    }

    public SequenceEffect Read(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<SequenceEffect>? instanceProvider = null)
    {
        var nodeSequence = (SequenceDataNode) node["effects"];
        var effects = new EntityEffect[nodeSequence.Count];
        var variableArray = new(List<IEntityEffectContextKey>? In, List<IEntityEffectContextKey>? Out)[nodeSequence.Count];
        var definedOuts = new Dictionary<string, Type>();
        var typeCounter = new Dictionary<Type, int>();
        var definedOutIndexes = new Dictionary<string, int>();

        StringBuilder? errorBuilder = null;

        for (var i = 0; i < nodeSequence.Count; i++)
        {
            var listNode = nodeSequence[i];
            var effect = serializationManager.Read<EntityEffect>(listNode, context, notNullableOverride: false);

            List<IEntityEffectContextKey>? outKeys = null;
            if (effect is IOutSequenceEntityEffect outEffect)
            {
                foreach (var key in outEffect.OutKeys)
                {
                    if (key == null)
                        continue;

                    if (definedOuts.TryAdd(key.VariableName, key.StoredType))
                    {
                        outKeys ??= [];
                        outKeys.Add(key);
                        continue;
                    }

                    // There can only ever be one output of a variable
                    errorBuilder ??= new StringBuilder();
                    errorBuilder.AppendLine($"{key.VariableName} output variable was defined twice.");
                }
            }

            List<IEntityEffectContextKey>? inKeys = null;
            if (effect is IInSequenceEntityEffect inEffect)
            {
                foreach (var key in inEffect.InKeys)
                {
                    if (key == null)
                        continue;

                    inKeys ??= [];
                    inKeys.Add(key);
                }
            }

            effects[i] = effect;
            variableArray[i] = (inKeys, outKeys);
        }

        foreach (var (name, type) in definedOuts)
        {
            typeCounter.TryAdd(type, 0);
            definedOutIndexes.Add(name, typeCounter[type]);
            typeCounter[type]++;
        }

        for (int i = 0; i < variableArray.Length; i++)
        {
            var outKeys = variableArray[i].Out;
            if (outKeys != null)
            {
                foreach (var key in outKeys)
                {
                    key.Index = definedOutIndexes[key.VariableName];
                }
            }

            var inKeys = variableArray[i].In;
            if (inKeys != null)
            {
                foreach (var key in inKeys)
                {
                    key.Index = definedOutIndexes[key.VariableName];
                }
            }
        }

        return new SequenceEffect(effects);
    }
}
