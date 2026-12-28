using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Temperature.Components;
using Robust.Client.GameObjects;

namespace Content.Client.Chemistry.Visualizers;

public sealed partial class ThermobathVisualizerSystem : VisualizerSystem<ThermobathComponent>
{
    protected override void OnAppearanceChange(
        EntityUid uid,
        ThermobathComponent component,
        ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        AppearanceSystem.TryGetData(uid, ThermobathVisuals.HasBeaker, out bool hasBeaker, args.Component);
        AppearanceSystem.TryGetData(uid, ThermobathVisuals.ActiveMode, out ThermoregulatorActiveMode activeMode, args.Component);

        var heating = activeMode == ThermoregulatorActiveMode.Heating;
        var cooling = activeMode == ThermoregulatorActiveMode.Cooling;
        var idle = activeMode == ThermoregulatorActiveMode.Idle;

        var sprite = (uid, args.Sprite);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.Heating, heating);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.Cooling, cooling);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.Open, !hasBeaker);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.Beaker, hasBeaker);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.LidIdle, hasBeaker && idle);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.LidCooling, hasBeaker && cooling);
        SpriteSystem.LayerSetVisible(sprite, ThermobathVisualLayers.LidHeating, hasBeaker && heating);
    }
}
