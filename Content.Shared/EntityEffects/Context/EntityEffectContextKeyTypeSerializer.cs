using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared.EntityEffects.Context;

[TypeSerializer]
public sealed class EntityEffectContextKeyTypeSerializer<T> :
    ITypeSerializer<EntityEffectContextKey<T>, ValueDataNode>,
    ITypeSerializer<EntityEffectCollectionKey<T>, ValueDataNode>,
    ITypeSerializer<EntityEffectCollectionKey<T>, MappingDataNode>
{
    public ValidationNode Validate(ISerializationManager serializationManager,
        ValueDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        return ValidateVariableName(node);
    }

    public ValidationNode Validate(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        if (!node.TryGetValue(EntityEffectCollectionKey<T>.NameField, out var nameNode)
            || nameNode is not ValueDataNode name)
            return new ErrorNode(node, "Name of a collection variable wasn't specified.");

        if (!node.TryGetValue(EntityEffectCollectionKey<T>.LengthField, out var lengthNode)
            || lengthNode is not ValueDataNode length
            || !int.TryParse(length.Value, out var lengthValue))
            return new ErrorNode(node, "Length of a collection variable wasn't specified.");

        if (lengthValue == 1)
            return new ErrorNode(node, "Specifying length 1 for a collection variable is redundant, replace it with a value node containing the variable name.");

        return ValidateVariableName(name);
    }

    private static ValidationNode ValidateVariableName(ValueDataNode node)
    {
        if (string.IsNullOrWhiteSpace(node.Value))
            return new ErrorNode(node, "Variable name cannot be an empty value.");

        if (long.TryParse(node.Value[0].ToString(), out _))
            return new ErrorNode(node, "Variable name cannot start with number.");

        // TODO maybe enforce more better variable naming here to prevent some weird cases
        // For now just ensuring that it's not a number should be enough

        return new ValidatedValueNode(node);
    }

    public EntityEffectContextKey<T> Read(ISerializationManager serializationManager,
        ValueDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<EntityEffectContextKey<T>>? instanceProvider = null)
    {
        // A valid index will be assigned by the Sequence effect serializer later.
        return new EntityEffectContextKey<T>(node.Value, -1);
    }

    public EntityEffectCollectionKey<T> Read(ISerializationManager serializationManager,
        ValueDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<EntityEffectCollectionKey<T>>? instanceProvider = null)
    {
        // A valid index will be assigned by the Sequence effect serializer later.
        // The default length is 1, which basically turns it into a normal slot.
        return new EntityEffectCollectionKey<T>(node.Value, -1, 1);
    }

    public EntityEffectCollectionKey<T> Read(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<EntityEffectCollectionKey<T>>? instanceProvider = null)
    {
        var idNode = (ValueDataNode) node[EntityEffectCollectionKey<T>.NameField];
        var lengthNode = (ValueDataNode) node[EntityEffectCollectionKey<T>.LengthField];
        return new EntityEffectCollectionKey<T>(idNode.Value, -1, lengthNode.AsInt());
    }

    public DataNode Write(ISerializationManager serializationManager,
        EntityEffectContextKey<T> value,
        IDependencyCollection dependencies,
        bool alwaysWrite = false,
        ISerializationContext? context = null)
    {
        return new ValueDataNode(value.VariableName);
    }

    public DataNode Write(ISerializationManager serializationManager,
        EntityEffectCollectionKey<T> value,
        IDependencyCollection dependencies,
        bool alwaysWrite = false,
        ISerializationContext? context = null)
    {
        var dict = new Dictionary<string, DataNode>
        {
            [EntityEffectCollectionKey<T>.NameField] = new ValueDataNode(value.VariableName),
        };

        if (value.Length != 1)
            dict.Add(EntityEffectCollectionKey<T>.LengthField, new ValueDataNode(value.Length.ToString()));

        return new MappingDataNode(dict);
    }
}
