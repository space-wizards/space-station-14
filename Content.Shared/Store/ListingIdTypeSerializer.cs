using Robust.Shared.EntitySerialization;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared.Store;

[TypeSerializer]
public sealed partial class ListingIdTypeSerializer : ITypeSerializer<ListingId, ValueDataNode>
{
    [Dependency] private IEntityManager _entMan = default!;

    public ValidationNode Validate(ISerializationManager serializationManager,
        ValueDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        if (int.TryParse(node.Value, out var id) && id < 0)
            return new ValidatedValueNode(node); // Custom listing

        if (context is EntitySerializer ctx
            && ctx.EntMan.System<SharedStoreSystem>().TryGetListing(node.Value, out _))
            return new ValidatedValueNode(node); // Prototype ID listing

        return new ErrorNode(node, $"{nameof(ListingId)} can't be stored in YAML prototypes");
    }

    public ListingId Read(ISerializationManager serializationManager,
        ValueDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<ListingId>? instanceProvider = null)
    {
        if (int.TryParse(node.Value, out var id) && id < 0)
            return new ListingId(id); // Custom listing

        if (context is not EntitySerializer ctx)
            throw new InvalidMappingException($"{nameof(ListingId)} can't be stored in YAML prototypes");

        return ctx.EntMan.System<SharedStoreSystem>().TryGetListing(node.Value, out var listingId)
            ? listingId.Value // Prototype ID listing
            : throw new InvalidMappingException($"Could not parse {nameof(ListingId)}: {node.Value}");
    }

    public DataNode Write(ISerializationManager serializationManager,
        ListingId value,
        IDependencyCollection dependencies,
        bool alwaysWrite = false,
        ISerializationContext? context = null)
    {
        if (value.IsCustom)
            return serializationManager.WriteValue(value.Id, alwaysWrite, context);

        var system = _entMan.SystemOrNull<SharedStoreSystem>();
        if (system == null)
            throw new InvalidMappingException($"{nameof(ListingId)} can't be stored in YAML prototypes");

        return system.TryGetListing(value, out var listingId)
            ? serializationManager.WriteValue(listingId.ID, alwaysWrite, context, notNullableOverride: false)
            : throw new InvalidMappingException($"Invalid {nameof(ListingId)} stored in an entity: {value.Id}");
    }
}
