using Content.Client.DisplacementMap;
using Content.Shared.Body;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client.Body;

public sealed partial class VisualOrganVisualizer : VisualizerSystem<VisualOrganComponent>
{
    [Dependency] private DisplacementMapSystem _displacement = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<VisualOrganComponent> ent, ref ComponentInit args)
    {
        if (!TryInitLayers(ent))
        {
            Log.Error($"Failed to setup organ layers on {ent}.");
        }
    }

    /// <summary>
    /// This sets up the initial layers on an organ using <see cref="VisualOrganComponent.Layer" /> and
    /// <see cref="HumanoidVisualLayersExtension.Sublayers" />.
    /// </summary>
    /// <param name="ent"> The organ that needs layers setup. </param>
    /// <returns>
    /// False if <see cref="SpriteComponent"/> not present or <see cref="VisualOrganComponent.Layer" />
    /// is not a <see cref="HumanoidVisualLayers" />.
    /// </returns>
    private bool TryInitLayers(Entity<VisualOrganComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return false;

        if (!SpriteSystem.LayerMapTryGet((ent.Owner, sprite), ent.Comp.Layer, out var baseIndex, false))
        {
            if (!SpriteSystem.TryGetLayer((ent.Owner, sprite), 0, out _, false))
                SpriteSystem.AddBlankLayer((ent.Owner, sprite), index: 0);

            SpriteSystem.LayerMapSet((ent.Owner, sprite), ent.Comp.Layer, 0);
        }

        var layerIndex = baseIndex;

        if (ent.Comp.Layer is not HumanoidVisualLayers layer)
            return true;

        foreach (var subLayer in HumanoidVisualLayersExtension.Sublayers(layer))
        {
            if (SpriteSystem.LayerMapTryGet((ent.Owner, sprite), subLayer, out var index, false))
            {
                layerIndex = index;
                continue;
            }

            layerIndex++;
            SpriteSystem.AddBlankLayer((ent.Owner, sprite), index: layerIndex);
            SpriteSystem.LayerMapSet((ent.Owner, sprite), subLayer, layerIndex);
        }

        return true;
    }

    // no Entity<T> for you I guess
    protected override void OnAppearanceChange(EntityUid uid, VisualOrganComponent visuals, ref AppearanceChangeEvent args)
    {
        args.TryGetData<string>(VisualOrganKeys.Displacement, out var displacement);
        args.TryGetData<HumanoidVisualLayers?>(VisualOrganKeys.Layer, out var layer);
        DisplacementDataPrototype? displacementProto = null;
        if (displacement != null)
            ProtoMan.Resolve(displacement, out displacementProto);

        args.TryGetData<NetEntity?>(VisualOrganKeys.Body, out var body);
        args.TryGetData<PrototypeLayerData>(VisualOrganKeys.Sprite, out var sprite);
        args.TryGetData<bool>(VisualOrganKeys.ForceUpdate, out var forceUpdate);
        if (forceUpdate)
            AppearanceSystem.SetData(uid, VisualOrganKeys.ForceUpdate, false);

        if (layer == null || sprite == null)
            return;

        var bodyEnt = GetEntity(body);

        if (bodyEnt != null && bodyEnt != EntityUid.Invalid)
        {
            ApplyVisual(bodyEnt.Value, layer, sprite, displacementProto?.Displacement);
        }
    }

    private void ApplyVisual(Entity<SpriteComponent?> target, Enum layer, PrototypeLayerData data, DisplacementData? displacement)
    {
        if (!Resolve(target.Owner, ref target.Comp, false))
            return;

        if (!SpriteSystem.LayerMapTryGet(target, layer, out var index, true))
            return;

        SpriteSystem.LayerSetData(target, index, data);

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        if (displacement != null)
        {
            _displacement.TryAddDisplacement(displacement,
                targetSprite,
                index,
                layer,
                out _);
        }

        if (displacement == null)
        {
            _displacement.EnsureDisplacementIsNotOnSprite((target, Comp<SpriteComponent>(target)), layer);
        }
    }

    [Access(typeof(VisualBodySystem), Other = AccessPermissions.None)]
    public void RemoveVisual(Entity<SpriteComponent?> target, Enum layer)
    {
        if (!Resolve(target.Owner, ref target.Comp, false))
            return;

        if (!SpriteSystem.LayerMapTryGet(target, layer, out var index, true))
            return;

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        SpriteSystem.LayerSetRsiState(target, index, RSI.StateId.Invalid);

        _displacement.EnsureDisplacementIsNotOnSprite((targetSprite, Comp<SpriteComponent>(target)), layer);
    }
}
