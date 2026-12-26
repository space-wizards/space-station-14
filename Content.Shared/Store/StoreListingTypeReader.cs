using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Serialization.TypeSerializers.Interfaces;

namespace Content.Shared.Store;

[TypeSerializer]
public sealed partial class StoreListingTypeReader : ITypeReader<StoreListing, MappingDataNode>
{
    [Dependency] private IPrototypeManager _protoMan = default!;

    public ValidationNode Validate(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        ISerializationContext? context = null)
    {
        if (node.TryGetValue("id", out var idNode))
            return serializationManager.ValidateNode<ProtoId<ListingPrototype>>(idNode);

        return serializationManager.ValidateNode<StoreListing>(node);
    }

    public StoreListing Read(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<StoreListing>? instanceProvider = null)
    {
        var listing = serializationManager.Read<StoreListing>(node, context);
        if (node.TryGetValue("id", out var idNode))
            listing.Data = _protoMan.Index<ListingPrototype>(((ValueDataNode)idNode).Value).Data;

        return listing;
    }
}
