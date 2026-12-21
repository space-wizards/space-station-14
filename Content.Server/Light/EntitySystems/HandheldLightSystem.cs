using Content.Server.Actions;
using Content.Server.Popups;
using Content.Shared.Actions;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Rounding;
using Content.Shared.Toggleable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Light.EntitySystems;

public sealed partial class HandheldLightSystem : SharedHandheldLightSystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private ActionContainerSystem _actionContainer = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPointLightSystem _lights = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextUpdate;

    private readonly HashSet<Entity<HandheldLightComponent>> _activeLights = new();

    [SubscribeLocalEvent]
    private void OnBatteryStateChanged(Entity<HandheldLightComponent> ent, ref BatteryStateChangedEvent args)
    {
        if (args.NewState == BatteryState.Empty)
            TurnOff(ent, false);
    }

    [SubscribeLocalEvent]
    private void OnPowerCellSlotEmpty(Entity<HandheldLightComponent> ent, ref PowerCellSlotEmptyEvent args)
    {
        TurnOff(ent, false);
    }

    [SubscribeLocalEvent]
    private void OnEntInserted(Entity<HandheldLightComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        // Not guaranteed to be the correct container for our slot, I don't care.
        UpdateLevel(ent);
    }

    [SubscribeLocalEvent]
    private void OnEntRemoved(Entity<HandheldLightComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        // Ditto above
        UpdateLevel(ent);
    }

    [SubscribeLocalEvent]
    private void OnGetActions(EntityUid uid, HandheldLightComponent component, GetItemActionsEvent args)
    {
        args.AddAction(ref component.ToggleActionEntity, component.ToggleAction);
    }

    [SubscribeLocalEvent]
    private void OnToggleAction(Entity<HandheldLightComponent> ent, ref ToggleActionEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.Activated)
            TurnOff(ent);
        else
            TurnOn(args.Performer, ent);

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnGetState(Entity<HandheldLightComponent> ent, ref ComponentGetState args)
    {
        args.State = new HandheldLightComponent.HandheldLightComponentState(ent.Comp.Activated, GetLevel(ent));
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<HandheldLightComponent> ent, ref MapInitEvent args)
    {
        var component = ent.Comp;
        if (HasComp<ItemComponent>(ent))
            _actionContainer.EnsureAction(ent, ref component.ToggleActionEntity, component.ToggleAction);
        else
            _actions.AddAction(ent, ref component.ToggleActionEntity, component.ToggleAction);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(EntityUid uid, HandheldLightComponent component, ref ComponentShutdown args)
    {
        _actions.RemoveAction(component.ToggleActionEntity);
    }

    private byte? GetLevel(Entity<HandheldLightComponent> ent, float? charge = null)
    {
        // Currently every single flashlight has the same number of levels for status and that's all it uses the charge for
        // Thus we'll just check if the level changes.

        if (charge == null)
        {
            if (!_powerCell.TryGetBatteryFromSlotOrEntity(ent.Owner, out var battery))
                return null;

            charge = _battery.GetCharge(battery.Value.AsNullable());
        }

        if (MathHelper.CloseToPercent(charge.Value, 0) || ent.Comp.Wattage > charge)
            return 0;

        return (byte?)ContentHelpers.RoundToNearestLevels(charge.Value / ent.Comp.ChargeAmount * 255, 255, HandheldLightComponent.StatusLevels);
    }

    [SubscribeLocalEvent]
    private void OnRemove(Entity<HandheldLightComponent> ent, ref ComponentRemove args)
    {
        _activeLights.Remove(ent);
    }

    [SubscribeLocalEvent]
    private void OnActivate(Entity<HandheldLightComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || !ent.Comp.ToggleOnInteract)
            return;

        if (ToggleStatus(args.User, ent))
            args.Handled = true;
    }

    /// <summary>
    ///     Illuminates the light if it is not active, extinguishes it if it is active.
    /// </summary>
    /// <returns>True if the light's status was toggled, false otherwise.</returns>
    public bool ToggleStatus(EntityUid user, Entity<HandheldLightComponent> ent)
    {
        return ent.Comp.Activated ? TurnOff(ent) : TurnOn(user, ent);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _activeLights.Clear();
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var toRemove = new RemQueue<Entity<HandheldLightComponent>>();

        foreach (var handheld in _activeLights)
        {
            if (handheld.Comp.Deleted)
            {
                toRemove.Add(handheld);
                continue;
            }

            if (Paused(handheld))
                continue;

            TryUpdate(handheld);
        }

        foreach (var light in toRemove)
        {
            _activeLights.Remove(light);
        }
    }

    public override bool TurnOff(Entity<HandheldLightComponent> ent, bool makeNoise = true)
    {
        if (!ent.Comp.Activated || !_lights.TryGetLight(ent, out var pointLightComponent))
        {
            return false;
        }

        _lights.SetEnabled(ent, false, pointLightComponent);
        SetActivated(ent, false, ent, makeNoise);
        _activeLights.Remove(ent);
        return true;
    }

    public override bool TurnOn(EntityUid user, Entity<HandheldLightComponent> uid)
    {
        var component = uid.Comp;
        if (component.Activated || !_lights.TryGetLight(uid, out var pointLightComponent))
        {
            return false;
        }

        if (!_powerCell.TryGetBatteryFromSlotOrEntity(uid.Owner, out var battery))
        {
            _audio.PlayPvs(_audio.ResolveSound(component.TurnOnFailSound), uid);
            _popup.PopupEntity(Loc.GetString("handheld-light-component-cell-missing-message"), uid, user);
            return false;
        }

        // To prevent having to worry about frame time in here.
        // Let's just say you need a whole second of charge before you can turn it on.
        // Simple enough.
        if (component.Wattage > _battery.GetCharge(battery.Value.AsNullable()))
        {
            _audio.PlayPvs(_audio.ResolveSound(component.TurnOnFailSound), uid);
            _popup.PopupEntity(Loc.GetString("handheld-light-component-cell-dead-message"), uid, user);
            return false;
        }

        _lights.SetEnabled(uid, true, pointLightComponent);
        SetActivated(uid, true, component, true);
        _activeLights.Add(uid);
        _battery.RefreshChargeRate(battery.Value.AsNullable());

        return true;
    }

    public void TryUpdate(Entity<HandheldLightComponent> uid)
    {
        var component = uid.Comp;
        if (!_powerCell.TryGetBatteryFromSlotOrEntity(uid.Owner, out var battery))
        {
            TurnOff(uid, false);
            return;
        }

        var appearanceComponent = EntityManager.GetComponentOrNull<AppearanceComponent>(uid);

        var currentCharge = _battery.GetCharge(battery.Value.AsNullable());
        var chargeFraction = currentCharge / uid.Comp.ChargeAmount;

        if (chargeFraction >= 0.30)
        {
            _appearance.SetData(uid, HandheldLightVisuals.Power, HandheldLightPowerStates.FullPower, appearanceComponent);
        }
        else if (chargeFraction >= 0.10)
        {
            _appearance.SetData(uid, HandheldLightVisuals.Power, HandheldLightPowerStates.LowPower, appearanceComponent);
        }
        else
        {
            _appearance.SetData(uid, HandheldLightVisuals.Power, HandheldLightPowerStates.Dying, appearanceComponent);
        }

        //if (component.Activated && !_battery.TryUseCharge(battery.Value.AsNullable(), component.Wattage * frameTime))
        //    TurnOff(uid, false);

        UpdateLevel(uid, currentCharge);
    }

    private void UpdateLevel(Entity<HandheldLightComponent> ent, float? charge = null)
    {
        var level = GetLevel(ent, charge);

        if (level == ent.Comp.Level)
            return;

        ent.Comp.Level = level;
        Dirty(ent);
    }
}
