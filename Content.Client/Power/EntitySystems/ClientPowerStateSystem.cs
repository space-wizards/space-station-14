using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Robust.Client.GameObjects;

namespace Content.Client.Power.EntitySystems;

/// <inheritdoc/>
public sealed partial class ClientPowerStateSystem : PowerStateSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    /// <summary> Forces update of UI if it is currently open. </summary>
    [SubscribeLocalEvent]
    private void OnAfterPowerState(Entity<PowerStateComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_ui.TryGetOpenUi(ent.Owner, PowerToggleAndModesUiKey.Key, out var bui))
            bui.Update();
    }

    /// <summary>
    /// Updates visual appearance according to provided changes.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAppearanceChange(Entity<PowerStateComponent> ent, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        var uid = ent.Owner;
        var component = ent.Comp;

        if (!_appearance.TryGetData<PowerStateDeviceVisualState>(uid, PowerStateDeviceVisuals.VisualState, out var state, args.Component))
            state = PowerStateDeviceVisualState.Off;

        if (!_sprite.LayerMapTryGet((uid, args.Sprite), PowerStateDeviceVisualLayers.Lights, out var layer, false))
            return;

        switch (state)
        {
            case PowerStateDeviceVisualState.On:
                if (component.WorkingState == null)
                    break;
                _sprite.LayerSetVisible((uid, args.Sprite), layer, true);
                _sprite.LayerSetRsiState((uid, args.Sprite), layer, component.WorkingState);
                break;
            case PowerStateDeviceVisualState.Underpowered:
                if (component.UnderpoweredState == null)
                    break;
                _sprite.LayerSetVisible((uid, args.Sprite), layer, true);
                _sprite.LayerSetRsiState((uid, args.Sprite), layer, component.UnderpoweredState);
                break;
            case PowerStateDeviceVisualState.Off:
                _sprite.LayerSetVisible((uid, args.Sprite), layer, false);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }
}
