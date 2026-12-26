using Content.Shared.EntityEffects.Effects;
using Robust.Shared.Serialization.Markdown.Mapping;

namespace Content.Shared.EntityEffects.Context;

/// <summary>
/// Manager responsible for initializing variables in nested entity effects.
/// </summary>
public sealed class EntityEffectContextManager
{
    private readonly Dictionary<NestedEffect, MappingDataNode> _sources = new();

    public void Initialize()
    {

    }

    
}
