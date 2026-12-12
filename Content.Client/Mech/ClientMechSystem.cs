using Content.Client.Popups;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using Content.Shared.Mech.Systems;
using Robust.Client.GameObjects;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.Mech;

/// <inheritdoc/>
public sealed partial class ClientMechSystem : MechSystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    /// <summary>
    /// Handles the action to open the equipment menu.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnToggleEquipmentAction(Entity<MechComponent> mech, ref MechToggleEquipmentEvent args)
    {
        if (args.Handled)
            return;

        if (Vehicle.GetOperatorOrNull(mech.Owner) != args.Performer)
            return;

        if (mech.Comp.EquipmentContainer.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("mech-radial-no-equipment"), mech.Owner);
            args.Handled = true;
            return;
        }

        _ui.OpenUi(mech.Owner, MechUiKey.EquipmentRadial, args.Performer, predicted: true);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnAppearanceChanged(Entity<MechComponent> ent, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (!_sprite.LayerExists((ent, args.Sprite), MechVisualLayers.Base))
            return;

        var state = ent.Comp.BaseState;
        var drawDepth = DrawDepth.Mobs;
        if (ent.Comp.BrokenState != null && args.TryGetData<bool>(MechVisuals.Broken, out var broken) && broken)
        {
            state = ent.Comp.BrokenState;
            drawDepth = DrawDepth.SmallMobs;
        }
        else if (ent.Comp.OpenState != null && args.TryGetData<bool>(MechVisuals.Open, out var open) && open)
        {
            state = ent.Comp.OpenState;
            drawDepth = DrawDepth.SmallMobs;
        }

        _sprite.LayerSetRsiState((ent, args.Sprite), MechVisualLayers.Base, state);
        _sprite.SetDrawDepth((ent, args.Sprite), (int)drawDepth);
    }
}
