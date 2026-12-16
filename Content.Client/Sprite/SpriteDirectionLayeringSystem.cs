using Robust.Client.GameObjects;
using Robust.Shared.Reflection;

namespace Content.Client.Sprite;

public sealed partial class SpriteDirectionLayeringSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IReflectionManager _reflection = default!;

    public override void FrameUpdate(float frameTime)
    {
        var query = EntityQueryEnumerator<SpriteDirectionLayeringComponent, TransformComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform, out var sprite))
        {
            if (!comp.DirtyOverrides)
                continue;

            RegenerateCachedOverrides((uid, comp));
            comp.DirtyOverrides = false;
        }
    }

    /// <summary>
    /// Marks an entity to have its cached layer overrides regenerated before rendering.
    /// Must be ran whenever new layers have been added or removed to ensure the indexes point to the correct layers.
    /// </summary>
    /// <param name="entity">The entity to update the overrides of.</param>
    public void DirtyCachedOverrides(Entity<SpriteDirectionLayeringComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return;

        entity.Comp.DirtyOverrides = true;
    }

    /// <summary>
    /// Tries to parse a key to an enum. Necessary since layer mapping takes both enums and strings as keys.
    /// </summary>
    private object ParseKey(string keyString)
    {
        if (_reflection.TryParseEnumReference(keyString, out var @enum))
            return @enum;

        return keyString;
    }

    private void RegenerateCachedOverrides(Entity<SpriteDirectionLayeringComponent?, SpriteComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp1, false))
            return;

        if (!Resolve(entity.Owner, ref entity.Comp2))
            return;

        foreach (var (direction, list) in entity.Comp1.DirectionLayers)
        {
            List<int>? subList;

            if (!entity.Comp1.CachedLayerOverrides.TryGetValue(direction, out subList))
                subList = new List<int>();
            else
                subList.Clear();

            for (var i = 0; i < list.Count; i++)
            {
                var key = list[i];

                var parsedKey = ParseKey(key);

                if (parsedKey is Enum enumkey)
                {
                    if (_sprite.LayerMapTryGet((entity.Owner, entity.Comp2), enumkey, out var index, true))
                        subList.Add(index);
                }
                else if (parsedKey is string stringkey)
                {
                    if (_sprite.LayerMapTryGet((entity.Owner, entity.Comp2), stringkey, out var index, true))
                        subList.Add(index);
                }
            }

            entity.Comp1.CachedLayerOverrides[direction] = subList;
        }

        _sprite.SetLayersOrderOverride((entity.Owner, entity.Comp2), entity.Comp1.CachedLayerOverrides, entity.Comp1.DirectionType);
    }
}
