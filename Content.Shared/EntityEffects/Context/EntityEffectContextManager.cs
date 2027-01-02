using Content.Shared.EntityConditions;
using Content.Shared.EntityEffects.Effects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;

namespace Content.Shared.EntityEffects.Context;

/// <summary>
/// Manager responsible for initializing variables in nested entity effects.
/// </summary>
public sealed partial class EntityEffectContextManager
{
    [Dependency] private ISerializationManager _serialization = default!;

    private bool _initialized;

    private Dictionary<TemplateEffect, MappingDataNode>? _variables = new();

    private readonly Dictionary<ProtoId<EntityEffectTemplatePrototype>, MappingDataNode> _prototypes = new();

    public const char VariablePrefix = '$';

    public void Initialize()
    {
        if (_variables == null)
        {
            _initialized = true;
            return;
        }

        foreach (var (effect, node) in _variables)
        {
            ReadWithVariablesInternal(effect, node);
        }

        _variables.Clear();
        _variables = null; // Clear the memory because after startup it's never used again
        _initialized = true;
    }

    public TemplateEffect ReadWithVariables(ProtoId<EntityEffectTemplatePrototype> id, MappingDataNode variables)
    {
        var effect = new TemplateEffect(id);
        // Variables will be applied later if the prototypes are still initializing.
        if (!_initialized)
        {
            _variables?.Add(effect, variables);
            return effect;
        }

        ReadWithVariablesInternal(effect, variables);
        return effect;
    }

    /// <summary>
    /// Adds or replaces a prototype in the internal dictionary.
    /// </summary>
    public void AddPrototype(EntityEffectTemplatePrototype proto, MappingDataNode mapping)
    {
        if (!_prototypes.TryAdd(proto.ID, mapping))
            _prototypes[proto.ID] = mapping;
    }

    private void ReadWithVariablesInternal(TemplateEffect effect, MappingDataNode variables)
    {
        if (!_prototypes.TryGetValue(effect.Proto, out var node))
            throw new ArgumentException($"'{effect.Proto}' {nameof(EntityEffectTemplatePrototype)} wasn't registered in {nameof(EntityEffectContextManager)}.");

        var newEffectsNode = ReplaceVariablesRecursive(node["effects"], variables);
        var effects = _serialization.Read<EntityEffect[]>(newEffectsNode, notNullableOverride: true);
        effect.Effects = effects;

        if (!node.TryGetValue("conditions", out var conditionsNode))
            return;

        var newConditionsNode = ReplaceVariablesRecursive(conditionsNode, variables);
        var conditions = _serialization.Read<EntityCondition[]>(newConditionsNode, notNullableOverride: true);
        effect.Conditions = conditions;
    }

    public static DataNode ReplaceVariablesRecursive(DataNode node, MappingDataNode variables)
    {
        switch (node)
        {
            case MappingDataNode mapping:
                var dict = new Dictionary<string, DataNode>(mapping.Count);
                foreach (var (key, nested) in mapping)
                {
                    var newKey = key;
                    if (newKey.StartsWith(VariablePrefix))
                        newKey = variables[key].ToString();

                    dict.Add(newKey, ReplaceVariablesRecursive(nested, variables));
                }
                return new MappingDataNode(dict);
            case SequenceDataNode sequence:
                var list = new List<DataNode>(sequence.Count);
                foreach (var nested in sequence)
                {
                    list.Add(ReplaceVariablesRecursive(nested, variables));
                }
                return new SequenceDataNode(list);
            case ValueDataNode value:
                var valueString = value.ToString();
                return !valueString.StartsWith(VariablePrefix) ? value : new ValueDataNode(variables[valueString].ToString());
            default:
                return node;
        }
    }

    public static void GetVariablesRecursive(DataNode node, HashSet<string> variables)
    {
        var cache = new Stack<DataNode>();
        cache.Push(node);
        var duplicates = 1;
        while (cache.Count > 0)
        {
            switch (cache.Pop())
            {
                case MappingDataNode mapping:
                    foreach (var (key, nested) in mapping)
                    {
                        if (key.StartsWith(VariablePrefix) && !variables.Add(key))
                            variables.Add($"DUPLICATE {key} #{duplicates++}");

                        cache.Push(nested);
                    }
                    break;
                case SequenceDataNode sequence:
                    foreach (var nested in sequence)
                    {
                        cache.Push(nested);
                    }
                    break;
                case ValueDataNode value:
                    var valueString = value.ToString();
                    if (valueString.StartsWith(VariablePrefix) && !variables.Add(valueString))
                        variables.Add($"DUPLICATE {valueString} #{duplicates++}");
                    break;
            }
        }
    }
}
