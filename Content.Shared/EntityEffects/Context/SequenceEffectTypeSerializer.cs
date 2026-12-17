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
public sealed class SequenceEffectTypeSerializer : ITypeReader<SequenceEffect, MappingDataNode>
{
    public ValidationNode Validate(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        if (!node.TryGetValue("effects", out var idNode))
            return new ErrorNode(node, "Sequence effect didn't specify any effects.");

        var nodeSequence = (SequenceDataNode) idNode;
        var validatedEffects = new List<ValidationNode>(nodeSequence.Count);
        var outs = new Dictionary<string, IEntityEffectContextKey>();
        var definedOutIndexes = new Dictionary<Type, int>();

        StringBuilder? errorBuilder = null;

        for (var i = 0; i < nodeSequence.Count; i++)
        {
            var listNode = nodeSequence[i];
            var effectNode = serializationManager.ValidateNode<EntityEffect>(listNode, context);
            validatedEffects.Add(effectNode);
            if (!effectNode.Valid)
                continue; // Can't verify an invalid EntityEffect

            var effect = serializationManager.Read<EntityEffect>(listNode, context, notNullableOverride: false);
            if (effect is SequenceEffect)
            {
                errorBuilder ??= new StringBuilder();
                errorBuilder.AppendLine($"{nameof(SequenceEffect)} can't be nested into another {nameof(SequenceEffect)}.");
                continue;
            }
            
            if (effect is IInSequenceEntityEffect inEffect)
            {
                foreach (var key in inEffect.InKeys)
                {
                    if (key == null)
                        continue;

                    if (!outs.TryGetValue(key.VariableName, out var outKey))
                    {
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"'{key.VariableName}' output variable was not defined.");
                        continue;
                    }

                    if (key.StoredType != outKey.StoredType)
                    {
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"Can't assign output '{outKey.VariableName}', type {outKey.StoredType} variable to input '{key.VariableName}', type {key.StoredType.Name}.");
                        continue;
                    }

                    if (key is IEntityEffectCollectionKey collectionKey
                        && collectionKey.Length != 1)
                    {
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"Input collection variable '{key.VariableName}' should never specify length.");
                        continue;
                    }

                    // When we provide a whole collection into a singleton input,
                    // and if the collection isn't a single slot, some data will be thrown away without being handled.
                    // This is bad, but not game-breaking.
                    if (outKey is IEntityEffectCollectionKey outCollectionKey
                        && key is not IEntityEffectCollectionKey
                        && outCollectionKey.Length != 1)
                    {
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"Can't link collection output '{outCollectionKey.VariableName}' with slot input '{key.VariableName}'. Ensure that the length of the input collection is equal to 1.");
                        continue;
                    }

                    key.Index = outKey.Index;
                }
            }
            if (effect is IOutSequenceEntityEffect outEffect)
            {
                foreach (var key in outEffect.OutKeys)
                {
                    if (key == null)
                        continue;

                    if (!outs.TryAdd(key.VariableName, key))
                    {
                        // There can only ever be one output of a variable
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"'{key.VariableName}' output variable was defined twice.");
                    }

                    if (key is IEntityEffectCollectionKey collectionKey)
                    {
                        // Collections pre-emptively allocate more space.
                        definedOutIndexes.TryAdd(key.StoredType, 0);
                        var index = definedOutIndexes[key.StoredType];
                        key.Index = index;
                        definedOutIndexes[key.StoredType] += collectionKey.Length;
                    }
                    else
                    {
                        definedOutIndexes.TryAdd(key.StoredType, 0);
                        var index = definedOutIndexes[key.StoredType]++;
                        key.Index = index;
                    }
                }
            }
        }

        if (errorBuilder != null)
            return new ErrorNode(node, $"One or more errors occured while trying to read {nameof(SequenceEffect)} context: \n{errorBuilder}");

        return new ValidatedMappingNode(new Dictionary<ValidationNode, ValidationNode> { [new ValidatedValueNode(idNode)] = new ValidatedSequenceNode(validatedEffects)});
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
        var outs = new Dictionary<string, IEntityEffectContextKey>();
        var definedOutIndexes = new Dictionary<Type, int>();

        StringBuilder? errorBuilder = null;

        for (var i = 0; i < nodeSequence.Count; i++)
        {
            var listNode = nodeSequence[i];
            var effect = serializationManager.Read<EntityEffect>(listNode, context, notNullableOverride: false);
            effects[i] = effect;

            if (effect is IInSequenceEntityEffect inEffect)
            {
                foreach (var key in inEffect.InKeys)
                {
                    if (key == null)
                        continue;

                    if (!outs.TryGetValue(key.VariableName, out var outKey))
                    {
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"'{key.VariableName}' output variable was not defined.");
                        continue;
                    }

                    if (key.StoredType != outKey.StoredType)
                    {
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"Can't assign output '{outKey.VariableName}', type {outKey.StoredType} variable to input '{key.VariableName}', type {key.StoredType.Name}.");
                        continue;
                    }

                    key.Index = outKey.Index;

                    if (key is IEntityEffectCollectionKey collectionKey
                        && outKey is IEntityEffectCollectionKey outCollectionKey)
                    {
                        collectionKey.Length = outCollectionKey.Length;
                    }
                }
            }
            if (effect is IOutSequenceEntityEffect outEffect)
            {
                foreach (var key in outEffect.OutKeys)
                {
                    if (key == null)
                        continue;

                    if (!outs.TryAdd(key.VariableName, key))
                    {
                        // There can only ever be one output of a variable
                        errorBuilder ??= new StringBuilder();
                        errorBuilder.AppendLine($"'{key.VariableName}' output variable was defined twice.");
                    }

                    if (key is IEntityEffectCollectionKey collectionKey)
                    {
                        // Collections pre-emptively allocate more space.
                        definedOutIndexes.TryAdd(key.StoredType, 0);
                        var index = definedOutIndexes[key.StoredType];
                        key.Index = index;
                        definedOutIndexes[key.StoredType] += collectionKey.Length;
                    }
                    else
                    {
                        definedOutIndexes.TryAdd(key.StoredType, 0);
                        var index = definedOutIndexes[key.StoredType]++;
                        key.Index = index;
                    }
                }
            }
        }

        if (errorBuilder != null)
            throw new InvalidMappingException($"One or more errors occured while trying to read {nameof(SequenceEffect)} context: \n{errorBuilder}");

        return new SequenceEffect(effects);
    }
}
