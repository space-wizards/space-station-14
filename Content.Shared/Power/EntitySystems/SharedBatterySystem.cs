using Content.Shared.Cargo;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.Power.Components;
using Content.Shared.Rejuvenate;
using Content.Shared.Timing.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Timing;

namespace Content.Shared.Power.EntitySystems;

/// <summary>
/// Responsible for <see cref="BatteryComponent"/>.
/// </summary>
public abstract partial class SharedBatterySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private ScheduledUpdateSystem _scheduler = default!;

    private const double MaxScheduleSeconds = 1_000_000.0;

    private EntityQuery<MetaDataComponent> _metaQuery;
    private EntityQuery<BatterySelfRechargerComponent> _rechargerQuery;

    public override void Initialize()
    {
        base.Initialize();

        _metaQuery = GetEntityQuery<MetaDataComponent>();
        _rechargerQuery = GetEntityQuery<BatterySelfRechargerComponent>();

        SubscribeLocalEvent<BatteryComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<BatteryComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BatteryComponent, AfterAutoHandleStateEvent>(OnBatteryHandleState);
        SubscribeLocalEvent<BatteryComponent, ScheduledUpdateEvent<BatteryComponent>>(OnBatteryScheduledUpdate);
        SubscribeLocalEvent<BatteryComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BatteryComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<BatteryComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<BatteryComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<BatteryComponent, PriceCalculationEvent>(CalculateBatteryPrice);
        SubscribeLocalEvent<BatteryComponent, ChangeChargeEvent>(OnChangeCharge);
        SubscribeLocalEvent<BatteryComponent, GetChargeEvent>(OnGetCharge);
        SubscribeLocalEvent<BatterySelfRechargerComponent, RefreshChargeRateEvent>(OnRefreshChargeRate);
        SubscribeLocalEvent<BatterySelfRechargerComponent, ComponentStartup>(OnRechargerStartup);
        SubscribeLocalEvent<BatterySelfRechargerComponent, ComponentShutdown>(OnRechargerShutdown);
        SubscribeLocalEvent<BatterySelfRechargerComponent, ComponentRemove>(OnRechargerRemove);
        SubscribeLocalEvent<BatterySelfRechargerComponent, AfterAutoHandleStateEvent>(OnRechargerHandleState);
        SubscribeLocalEvent<BatterySelfRechargerComponent, ScheduledUpdateEvent<BatterySelfRechargerComponent>>(OnRechargerScheduledUpdate);
        SubscribeLocalEvent<BatteryVisualsComponent, ChargeChangedEvent>(OnVisualsChargeChanged);
        SubscribeLocalEvent<BatteryVisualsComponent, BatteryStateChangedEvent>(OnVisualsStateChanged);
    }

    protected virtual void OnStartup(Entity<BatteryComponent> ent, ref ComponentStartup args)
    {
        // In case a recharging component was added before the battery component itself.
        // Doing this only on map init is not enough because the charge rate is not a datafield, but cached, so it would get lost when reloading the game.
        // If we would make it a datafield then the integration tests would complain about modifying it before map init.
        // Don't do this in case the battery is not net synced, because then the client would raise events overwriting the networked server state on spawn.
        if (ent.Comp.NetSyncEnabled)
            RefreshChargeRate(ent.AsNullable());
        else if (ent.Comp.ChargeRate != 0f)
            UpdateActiveBattery(ent);

        UpdateActiveRecharger(ent.Owner);
    }

    private void OnShutdown(Entity<BatteryComponent> ent, ref ComponentShutdown args)
    {
        _scheduler.Cancel<BatteryComponent>(ent);
    }

    private void OnRechargerShutdown(Entity<BatterySelfRechargerComponent> ent, ref ComponentShutdown args)
    {
        _scheduler.Cancel<BatterySelfRechargerComponent>(ent);
    }

    private void OnBatteryHandleState(Entity<BatteryComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateActiveBattery(ent);
    }

    private void OnRechargerHandleState(Entity<BatterySelfRechargerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateActiveRecharger(ent);
    }

    private void OnBatteryScheduledUpdate(Entity<BatteryComponent> ent, ref ScheduledUpdateEvent<BatteryComponent> args)
    {
        if (ent.Comp.ChargeRate == 0f)
            return;

        if (!UpdateStateInternal(ent, args.Meta))
            UpdateActiveBattery(ent, args.Meta);
    }

    private void OnRechargerScheduledUpdate(Entity<BatterySelfRechargerComponent> ent, ref ScheduledUpdateEvent<BatterySelfRechargerComponent> args)
    {
        if (ent.Comp.NextAutoRecharge == null || _timing.CurTime < ent.Comp.NextAutoRecharge)
        {
            UpdateActiveRecharger(ent, args.Meta);
            return;
        }

        ent.Comp.NextAutoRecharge = null; // Don't refresh every tick.
        Dirty(ent, args.Meta);
        RefreshChargeRateInternal(ent.Owner, args.Meta); // Cooldown is over, apply the new recharge rate.
    }

    private void OnMapInit(Entity<BatteryComponent> ent, ref MapInitEvent args)
    {
        SetCharge(ent.AsNullable(), ent.Comp.StartingCharge);
        RefreshChargeRate(ent.AsNullable());
    }

    private void OnRejuvenate(Entity<BatteryComponent> ent, ref RejuvenateEvent args)
    {
        SetCharge(ent.AsNullable(), ent.Comp.MaxCharge);
    }

    private void OnEmpPulse(Entity<BatteryComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        UseCharge(ent.AsNullable(), args.EnergyConsumption);
    }

    private void OnExamine(Entity<BatteryComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (!HasComp<ExaminableBatteryComponent>(ent))
            return;

        var chargePercentRounded = 0;
        var currentCharge = GetCharge(ent.AsNullable());
        if (ent.Comp.MaxCharge != 0)
            chargePercentRounded = (int)(100 * currentCharge / ent.Comp.MaxCharge);
        args.PushMarkup(
            Loc.GetString(
                "examinable-battery-component-examine-detail",
                ("percent", chargePercentRounded),
                ("markupPercentColor", "green")
            )
        );
    }

    /// <summary>
    /// Gets the price for the power contained in an entity's battery.
    /// </summary>
    private void CalculateBatteryPrice(Entity<BatteryComponent> ent, ref PriceCalculationEvent args)
    {
        args.Price += GetCharge(ent.AsNullable()) * ent.Comp.PricePerJoule;
    }

    private void OnChangeCharge(Entity<BatteryComponent> ent, ref ChangeChargeEvent args)
    {
        if (args.ResidualValue == 0)
            return;

        args.ResidualValue -= ChangeCharge(ent.AsNullable(), args.ResidualValue);
    }

    private void OnGetCharge(Entity<BatteryComponent> ent, ref GetChargeEvent args)
    {
        args.CurrentCharge += GetCharge(ent.AsNullable());
        args.MaxCharge += ent.Comp.MaxCharge;
    }

    private void OnRefreshChargeRate(Entity<BatterySelfRechargerComponent> ent, ref RefreshChargeRateEvent args)
    {
        if (_timing.CurTime < ent.Comp.NextAutoRecharge)
            return; // Still on cooldown

        args.NewChargeRate += ent.Comp.AutoRechargeRate;
    }

    protected void UpdateActiveBattery(Entity<BatteryComponent> ent, MetaDataComponent? meta = null)
    {
        var battery = ent.Comp;
        if (battery.ChargeRate == 0f ||
            !float.IsFinite(battery.ChargeRate) ||
            !_metaQuery.Resolve(ent, ref meta, false) ||
            meta.EntityLifeStage >= EntityLifeStage.Terminating)
        {
            _scheduler.Cancel<BatteryComponent>(ent);
            return;
        }

        var curTime = _timing.CurTime;
        var dt = (curTime - battery.LastUpdate).TotalSeconds;
        var charge = Math.Clamp(battery.LastCharge + (float)(dt * battery.ChargeRate), 0f, battery.MaxCharge);

        TimeSpan nextChange;
        if (battery.ChargeRate > 0f)
        {
            if (battery.State == BatteryState.Full && charge >= battery.MaxCharge)
            {
                _scheduler.Cancel<BatteryComponent>(ent);
                return;
            }

            if (battery.State != BatteryState.Neither || charge >= battery.MaxCharge)
            {
                nextChange = TimeSpan.Zero;
            }
            else
            {
                var remaining = (double)(battery.MaxCharge - charge) / battery.ChargeRate;
                nextChange = curTime + TimeSpan.FromSeconds(Math.Clamp(remaining, 0.0, MaxScheduleSeconds));
            }
        }
        else
        {
            if (battery.MaxCharge <= 0f)
            {
                if (battery.State == BatteryState.Full)
                {
                    _scheduler.Cancel<BatteryComponent>(ent);
                    return;
                }

                nextChange = TimeSpan.Zero;
            }
            else if (battery.State == BatteryState.Empty && charge <= 0f)
            {
                _scheduler.Cancel<BatteryComponent>(ent);
                return;
            }
            else if (battery.State != BatteryState.Neither || charge <= 0f)
            {
                nextChange = TimeSpan.Zero;
            }
            else
            {
                var remaining = (double)charge / (-battery.ChargeRate);
                nextChange = curTime + TimeSpan.FromSeconds(Math.Clamp(remaining, 0.0, MaxScheduleSeconds));
            }
        }

        _scheduler.Schedule<BatteryComponent>(ent, nextChange, meta);
    }

    protected void UpdateActiveRecharger(EntityUid uid, MetaDataComponent? meta = null)
    {
        if (_rechargerQuery.TryComp(uid, out var recharger) && recharger.NextAutoRecharge != null)
            UpdateActiveRecharger((uid, recharger), meta);
    }

    private void UpdateActiveRecharger(Entity<BatterySelfRechargerComponent> ent, MetaDataComponent? meta = null)
    {
        if (ent.Comp.NextAutoRecharge is { } nextAuto &&
            _metaQuery.Resolve(ent, ref meta, false) &&
            meta.EntityLifeStage < EntityLifeStage.Terminating)
        {
            _scheduler.Schedule<BatterySelfRechargerComponent>(ent, nextAuto, meta);
        }
        else
        {
            _scheduler.Cancel<BatterySelfRechargerComponent>(ent);
        }
    }

    private void OnRechargerStartup(Entity<BatterySelfRechargerComponent> ent, ref ComponentStartup args)
    {
        // In case this component is added after the battery component.
        // Don't do this in case the battery is not net synced, because then the client would raise events overwriting the networked server state on spawn.
        if (ent.Comp.NetSyncEnabled)
            RefreshChargeRate(ent.Owner);

        if (ent.Comp.NextAutoRecharge != null)
            UpdateActiveRecharger(ent);
    }

    private void OnRechargerRemove(Entity<BatterySelfRechargerComponent> ent, ref ComponentRemove args)
    {
        _scheduler.Cancel<BatterySelfRechargerComponent>(ent);

        // We use ComponentRemove to make sure this component no longer subscribes to the refresh event.
        RefreshChargeRate(ent.Owner);
    }

    private void OnVisualsChargeChanged(Entity<BatteryVisualsComponent> ent, ref ChargeChangedEvent args)
    {
        // Update the appearance data for the charge rate.
        // We have a separate component for this to not duplicate the networking cost unless we actually use it.
        var state = BatteryChargingState.Constant;
        if (args.CurrentChargeRate > 0f)
            state = BatteryChargingState.Charging;
        else if (args.CurrentChargeRate < 0f)
            state = BatteryChargingState.Decharging;

        _appearance.SetData(ent.Owner, BatteryVisuals.Charging, state);
    }

    private void OnVisualsStateChanged(Entity<BatteryVisualsComponent> ent, ref BatteryStateChangedEvent args)
    {
        // Update the appearance data for the fill level (empty, full, in-between).
        // We have a separate component for this to not duplicate the networking cost unless we actually use it.
        _appearance.SetData(ent.Owner, BatteryVisuals.State, args.NewState);
    }
}
