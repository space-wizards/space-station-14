using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Validation;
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
        throw new NotImplementedException();
    }

    public EntityEffectTemplatePrototype Read(ISerializationManager serializationManager,
        MappingDataNode node,
        IDependencyCollection dependencies,
        SerializationHookContext hookCtx,
        ISerializationContext? context = null,
        ISerializationManager.InstantiationDelegate<EntityEffectTemplatePrototype>? instanceProvider = null)
    {
        // Oh god. Here comes the shenanigans.
        // The only reason why it's done manually here is that
        // EntityEffectContextManager needs to get the YAML mapping of the prototype.
        // No idea if the engine can expose the YAML safely for all prototypes,
        // so instead I will just do everything myself and 'steal' the mapping during serialization.
#pragma warning disable RA0039
        var proto = new EntityEffectTemplatePrototype(node["id"].ToString());
#pragma warning restore RA0039

        if (node.TryGetValue("guidebook", out var guideNode))
            proto.GuidebookText = serializationManager.Read<LocId>(guideNode);

        _contextMan.AddPrototype(proto, node);
        return proto;
    }
}
