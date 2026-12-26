using System.Diagnostics.CodeAnalysis;
using Content.Client.Sprite;
using Content.Shared.DisplacementMap;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Client.DisplacementMap;

public sealed partial class DisplacementMapSystem : EntitySystem
{
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SpriteDirectionLayeringSystem _spriteDirection = default!;

    //needs to be replaced later: see comment on line 48
    private static readonly ProtoId<ShaderPrototype> UnshadedID = "unshaded";
    public static readonly ProtoId<ShaderPrototype> DisplacedUnshaded = "DisplacedDrawUnshaded";

    private static string? BuildDisplacementLayerKey(object key)
    {
        return key.ToString() is null ? null : $"{key}-displacement";
    }

    /// <summary>
    /// Attempting to apply a displacement map to a specific layer of SpriteComponent
    /// </summary>
    /// <param name="data">Information package for applying the displacement map</param>
    /// <param name="sprite">Entity with SpriteComponent</param>
    /// <param name="index">Index of the layer where the new map layer will be added</param>
    /// <param name="key">Unique layer key, which will determine which layer to apply displacement map to</param>
    /// <param name="displacementKey">The key of the new displacement map layer added by this function.</param>
    /// <returns></returns>
    public bool TryAddDisplacement(
        DisplacementData data,
        Entity<SpriteComponent> sprite,
        int index,
        object key,
        [NotNullWhen(true)] out string? displacementKey
    )
    {
        displacementKey = BuildDisplacementLayerKey(key);
        if (displacementKey is null)
            return false;

        if (EnsureDisplacementIsNotOnSprite(sprite, key))
            index--;

        if (data.ShaderOverride is not null)
        {
            //TODO : this is a kinda janky workaround for the fact that the current rendering pipeline does not have
            //proper support for multiple shaders on a given layer (or an ubershader to handle stacking all of the effects well)
            //should be replaced by an engine-level solution, but this is an adequate temporary solution.
            //what's that phrase about temporary solutions?
            sprite.Comp.LayerSetShader(index,
                (sprite.Comp[index] is SpriteComponent.Layer layer && layer.ShaderPrototype == UnshadedID)
                    ? data.ShaderOverrideUnshaded
                    : data.ShaderOverride);
        }

        if (!data.SizeMaps.ContainsKey(32))
        {
            Log.Error($"DISPLACEMENT: {displacementKey} don't have 32x32 default displacement map");
            return false;
        }

        // We choose a displacement map from the possible ones, matching the size with the original layer size.
        // If there is no such a map, we use a standard 32 by 32 one
        var displacementDataLayer = data.SizeMaps[EyeManager.PixelsPerMeter];
        var actualRSI = _sprite.LayerGetEffectiveRsi(sprite.AsNullable(), index);
        if (actualRSI is not null)
        {
            if (actualRSI.Size.X != actualRSI.Size.Y)
            {
                Log.Warning(
                    $"DISPLACEMENT: {displacementKey} has a resolution that is not 1:1, things can look crooked");
            }

            var layerSize = actualRSI.Size.X;
            if (data.SizeMaps.TryGetValue(layerSize, out var map))
                displacementDataLayer = map;
        }

        // Set the defaults on the copy, as the data may be shared with component states and prototypes.
        var displacementLayer = _serialization.CreateCopy(displacementDataLayer, notNullableOverride: true);

        //allows you not to write it every time in the YML
        displacementLayer.CopyToShaderParameters ??= new()
        {
            LayerKey = "dummy",
            ParameterTexture = "displacementMap",
            ParameterUV = "displacementUV",
        };

        if (key is Enum)
        {
            // We are doing this enum-to-string conversion here because CopyToShaderParameters.LayerKey only takes a string,
            // but LayerMap keys are stored as objects, and therefore can take enums.
            // There is a key parser in SpriteComponent but it requires the qualified (i.e. full) enum name.
            // It feels like CopyToShaderParameters should be able to just take objects, but until then:
            displacementLayer.CopyToShaderParameters!.LayerKey = $"enum.{key.GetType().Name}.{key}";
        }
        else
        {
            // This previously assigned a string reading "this is impossible" if key.ToString eval'd to false.
            // However, for the sake of sanity, we've changed this to assert non-null - !.
            // If this throws an error, we're not sorry. Nanotrasen thanks you for your service fixing this bug.
            displacementLayer.CopyToShaderParameters!.LayerKey = key.ToString()!;
        }

        _sprite.AddLayer(sprite.AsNullable(), displacementLayer, index);
        _sprite.SetAsParent(sprite, index, index + 1);
        _sprite.LayerMapSet(sprite.AsNullable(), displacementKey, index);

        _spriteDirection.DirtyCachedOverrides(sprite.Owner);

        return true;
    }

    /// <summary>
    /// Ensures that the displacement map associated with the given layer key is not in the Sprite's LayerMap.
    /// </summary>
    /// <param name="sprite">The sprite to remove the displacement layer from.</param>
    /// <param name="key">The key of the layer that is referenced by the displacement layer we want to remove.</param>
    /// <returns>Returns true if the displacement existed and was removed.</returns>
    public bool EnsureDisplacementIsNotOnSprite(Entity<SpriteComponent> sprite, object key)
    {
        var displacementLayerKey = BuildDisplacementLayerKey(key);
        if (displacementLayerKey is null)
            return false;

        if (_sprite.RemoveLayer(sprite.AsNullable(), displacementLayerKey, false))
        {
            //TODO : this is a kinda janky workaround for the fact that the current rendering pipeline does not have
            //proper support for multiple shaders on a given layer (or an ubershader to handle stacking all of the effects well)
            //Same reason as where the displacement is added initially
            var shader = sprite.Comp[key] is SpriteComponent.Layer layer && layer.ShaderPrototype == DisplacedUnshaded
                ? SpriteSystem.UnshadedId.Id
                : null;

            if (shader != null)
                sprite.Comp.LayerSetShader(key, shader);
            else
                sprite.Comp.LayerSetShader(key, null, null);

            _spriteDirection.DirtyCachedOverrides(sprite.Owner);

            return true;
        }

        return false;
    }
}
