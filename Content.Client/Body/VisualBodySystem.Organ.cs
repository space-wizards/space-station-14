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
            _displacement.TryAddDisplacement(displacement, targetSprite, index, layer, out _);
        else
            _displacement.EnsureDisplacementIsNotOnSprite((target, target.Comp), layer);
    }

    [Access(typeof(VisualBodySystem), Other = AccessPermissions.None)]
    public void RemoveVisual(Entity<SpriteComponent?> target, Enum layer)
    {
        if (!Resolve(target.Owner, ref target.Comp, false))
            return;

        if (!SpriteSystem.LayerMapTryGet(target, layer, out var index, true))
            return;

        SpriteSystem.LayerSetRsiState(target, index, RSI.StateId.Invalid);

        _displacement.EnsureDisplacementIsNotOnSprite((target, target.Comp), layer);
    }
}
