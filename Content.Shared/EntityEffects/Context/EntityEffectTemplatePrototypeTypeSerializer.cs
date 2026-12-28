using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared.EntityEffects.Context;

[TypeSerializer]
public sealed partial class EntityEffectTemplatePrototypeTypeSerializer : ITypeReader<EntityEffectTemplatePrototype, MappingDataNode>
{
    [Dependency] private EntityEffectContextManager _contextMan = default!;

    public ValidationNode Validate(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        var dict = new Dictionary<ValidationNode, ValidationNode>();

        if (!node.TryGetValue(EntityEffectTemplatePrototype.IDFieldName, out var idNode))
            return new ErrorNode(node, $"Prototype ID wasn't specified.");

        dict.Add(new ValidatedValueNode(new ValueDataNode(EntityEffectTemplatePrototype.IDFieldName)), new ValidatedValueNode(idNode));

        if (!node.TryGetValue(EntityEffectTemplatePrototype.VariablesFieldName, out var variablesNode)
            || variablesNode is not SequenceDataNode sequence)
            return new ErrorNode(node, $"{nameof(EntityEffectTemplatePrototype)} must specify a '{EntityEffectTemplatePrototype.VariablesFieldName}' node with list of used variables.");

        if (!node.TryGetValue(EntityEffectTemplatePrototype.EffectsFieldName, out var effectsNode))
            return new ErrorNode(node, $"{nameof(EntityEffectTemplatePrototype)} must specify an '{EntityEffectTemplatePrototype.EffectsFieldName}' node.");

        var set = new HashSet<string>();
        EntityEffectContextManager.GetVariablesRecursive(effectsNode, set);
        if (node.TryGetValue(EntityEffectTemplatePrototype.ConditionsFieldName, out var conditionsNode))
            EntityEffectContextManager.GetVariablesRecursive(conditionsNode, set);

        var otherSet = new HashSet<string>();
        foreach (var variable in sequence)
        {
            if (variable is not ValueDataNode valueNode)
                return new ErrorNode(node, $"All nodes inside {nameof(EntityEffectTemplatePrototype)} in '{EntityEffectTemplatePrototype.VariablesFieldName}' must be a value node.");

            otherSet.Add($"{EntityEffectContextManager.VariablePrefix}{valueNode.Value}");
        }

        foreach (var value in otherSet)
        {
            set.Remove(value);
        }

        // The prototype itself doesn't know which exact types it needs,
        // so actual type validation is done inside TemplateEffect.
        // Here we just check that the header corresponds to the actually defined variables.

        if (set.Count == 0 && otherSet.Count == 0)
            return new ValidatedMappingNode(dict);

        var actual = string.Join("\n", set);
        var specified = string.Join("\n", otherSet);
        return new ErrorNode(node, $"");
    }

    public EntityEffectTemplatePrototype Read(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<EntityEffectTemplatePrototype>? instanceProvider = null)
    {
        // Oh god. Here come the shenanigans.
        // The only reason why it's done manually here is that
        // EntityEffectContextManager needs to get the YAML mapping of the prototype.
        // No idea if the engine can expose the YAML safely for all prototypes,
        // so instead I will just do everything myself and 'steal' the mapping during serialization.
#pragma warning disable RA0039
        var proto = new EntityEffectTemplatePrototype(node[EntityEffectTemplatePrototype.IDFieldName].ToString());
#pragma warning restore RA0039

        if (node.TryGetValue(EntityEffectTemplatePrototype.GuidebookFieldName, out var guideNode))
            proto.GuidebookText = serializationManager.Read<LocId>(guideNode);

        _contextMan.AddPrototype(proto, node);
        return proto;
    }
}
