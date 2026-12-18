using Content.Shared.Cargo;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.Power.Components;
using Content.Shared.Rejuvenate;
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

    private const double MaxScheduleSeconds = 1_000_000.0;

    private EntityQuery<ActiveBatteryComponent> _activeBatteryQuery;
    private EntityQuery<ActiveBatteryRechargerComponent> _activeRechargerQuery;
    private readonly List<(EntityUid Uid, BatterySelfRechargerComponent Recharger, BatteryComponent Battery)> _dueRechargers = new();
    private readonly List<(EntityUid Uid, BatteryComponent Battery)> _dueBatteries = new();
    private TimeSpan _nextRechargerCheck = TimeSpan.MaxValue;
    private TimeSpan _nextBatteryCheck = TimeSpan.MaxValue;
    private TimeSpan _lastUpdateTime = TimeSpan.Zero;

    public override void Initialize()
    {
        base.Initialize();

        _activeBatteryQuery = GetEntityQuery<ActiveBatteryComponent>();
        _activeRechargerQuery = GetEntityQuery<ActiveBatteryRechargerComponent>();

        SubscribeLocalEvent<BatteryComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<BatteryComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BatteryComponent, AfterAutoHandleStateEvent>(OnBatteryHandleState);
        SubscribeLocalEvent<BatteryComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BatteryComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<BatteryComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<BatteryComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<BatteryComponent, PriceCalculationEvent>(CalculateBatteryPrice);
        SubscribeLocalEvent<BatteryComponent, ChangeChargeEvent>(OnChangeCharge);
        SubscribeLocalEvent<BatteryComponent, GetChargeEvent>(OnGetCharge);
        SubscribeLocalEvent<BatterySelfRechargerComponent, RefreshChargeRateEvent>(OnRefreshChargeRate);
        SubscribeLocalEvent<BatterySelfRechargerComponent, ComponentStartup>(OnRechargerStartup);
        SubscribeLocalEvent<BatterySelfRechargerComponent, ComponentRemove>(OnRechargerRemove);
        SubscribeLocalEvent<BatterySelfRechargerComponent, AfterAutoHandleStateEvent>(OnRechargerHandleState);
        SubscribeLocalEvent<ActiveBatteryComponent, EntityUnpausedEvent>(OnActiveBatteryUnpaused);
        SubscribeLocalEvent<ActiveBatteryRechargerComponent, EntityUnpausedEvent>(OnActiveRechargerUnpaused);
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

        UpdateActiveBattery(ent);
    }

    private void OnShutdown(Entity<BatteryComponent> ent, ref ComponentShutdown args)
    {
        if (_activeBatteryQuery.HasComp(ent))
            RemCompDeferred<ActiveBatteryComponent>(ent);
    }

    private void OnBatteryHandleState(Entity<BatteryComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateActiveBattery(ent);
    }

    private void OnRechargerHandleState(Entity<BatterySelfRechargerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateActiveRecharger(ent);
    }

    private void OnActiveBatteryUnpaused(Entity<ActiveBatteryComponent> ent, ref EntityUnpausedEvent args)
    {
        if (ent.Comp.NextStateChange > TimeSpan.Zero)
            ent.Comp.NextStateChange += args.PausedTime;

        _nextBatteryCheck = TimeSpan.Zero;
    }

    private void OnActiveRechargerUnpaused(Entity<ActiveBatteryRechargerComponent> ent, ref EntityUnpausedEvent args)
    {
        _nextRechargerCheck = TimeSpan.Zero;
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

    public override void Update(float frameTime)
    {
        var curTime = _timing.CurTime;
        if (curTime < _lastUpdateTime)
        {
            _nextRechargerCheck = TimeSpan.Zero;
            _nextBatteryCheck = TimeSpan.Zero;
        }
        _lastUpdateTime = curTime;

        if (curTime >= _nextRechargerCheck)
        {
            _dueRechargers.Clear();
            var nextRecharger = TimeSpan.MaxValue;
            var rechargerQuery = EntityQueryEnumerator<ActiveBatteryRechargerComponent, BatterySelfRechargerComponent, BatteryComponent>();
            while (rechargerQuery.MoveNext(out var uid, out _, out var recharger, out var battery))
            {
                if (recharger.NextAutoRecharge is not { } nextAuto)
                {
                    RemCompDeferred<ActiveBatteryRechargerComponent>(uid);
                    continue;
                }

                if (curTime < nextAuto)
                {
                    if (nextAuto < nextRecharger)
                        nextRecharger = nextAuto;
                    continue;
                }

                _dueRechargers.Add((uid, recharger, battery));
            }

            _nextRechargerCheck = nextRecharger;

            for (var i = 0; i < _dueRechargers.Count; i++)
            {
                var (uid, recharger, battery) = _dueRechargers[i];
                if (TerminatingOrDeleted(uid))
                    continue;

                recharger.NextAutoRecharge = null; // Don't refresh every tick.
                Dirty(uid, recharger);
                RemComp<ActiveBatteryRechargerComponent>(uid);
                RefreshChargeRate((uid, battery)); // Cooldown is over, apply the new recharge rate.
            }
        }

        if (curTime >= _nextBatteryCheck)
        {
            _dueBatteries.Clear();
            var nextBattery = TimeSpan.MaxValue;
            var batteryQuery = EntityQueryEnumerator<ActiveBatteryComponent, BatteryComponent>();
            while (batteryQuery.MoveNext(out var uid, out var active, out var battery))
            {
                if (battery.ChargeRate == 0f)
                {
                    RemCompDeferred<ActiveBatteryComponent>(uid);
                    continue;
                }

                if (curTime < active.NextStateChange)
                {
                    if (active.NextStateChange < nextBattery)
                        nextBattery = active.NextStateChange;
                    continue;
                }

                _dueBatteries.Add((uid, battery));
            }

            _nextBatteryCheck = nextBattery;

            for (var i = 0; i < _dueBatteries.Count; i++)
            {
                var (uid, battery) = _dueBatteries[i];
                if (TerminatingOrDeleted(uid))
                    continue;

                var prevState = battery.State;
                UpdateState((uid, battery));
                if (battery.State == prevState)
                    UpdateActiveBattery((uid, battery));
            }
        }
    }

    protected void UpdateActiveBattery(Entity<BatteryComponent> ent)
    {
        var battery = ent.Comp;
        if (TerminatingOrDeleted(ent) || battery.ChargeRate == 0f || !float.IsFinite(battery.ChargeRate))
        {
            if (_activeBatteryQuery.TryComp(ent, out var active) && active.LifeStage <= ComponentLifeStage.Running)
                RemCompDeferred<ActiveBatteryComponent>(ent);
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
                if (_activeBatteryQuery.TryComp(ent, out var active) && active.LifeStage <= ComponentLifeStage.Running)
                    RemCompDeferred<ActiveBatteryComponent>(ent);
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
                    if (_activeBatteryQuery.TryComp(ent, out var active) && active.LifeStage <= ComponentLifeStage.Running)
                        RemCompDeferred<ActiveBatteryComponent>(ent);
                    return;
                }

                nextChange = TimeSpan.Zero;
            }
            else if (battery.State == BatteryState.Empty && charge <= 0f)
            {
                if (_activeBatteryQuery.TryComp(ent, out var active) && active.LifeStage <= ComponentLifeStage.Running)
                    RemCompDeferred<ActiveBatteryComponent>(ent);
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

        var activeComp = EnsureComp<ActiveBatteryComponent>(ent);
        activeComp.NextStateChange = nextChange;
        if (nextChange < _nextBatteryCheck)
            _nextBatteryCheck = nextChange;
    }

    private void UpdateActiveRecharger(Entity<BatterySelfRechargerComponent> ent)
    {
        if (!TerminatingOrDeleted(ent) && ent.Comp.NextAutoRecharge is { } nextAuto)
        {
            EnsureComp<ActiveBatteryRechargerComponent>(ent);
            if (nextAuto < _nextRechargerCheck)
                _nextRechargerCheck = nextAuto;
        }
        else if (_activeRechargerQuery.TryComp(ent, out var active) && active.LifeStage <= ComponentLifeStage.Running)
        {
            RemCompDeferred<ActiveBatteryRechargerComponent>(ent);
        }
    }

    private void OnRechargerStartup(Entity<BatterySelfRechargerComponent> ent, ref ComponentStartup args)
    {
        // In case this component is added after the battery component.
        // Don't do this in case the battery is not net synced, because then the client would raise events overwriting the networked server state on spawn.
        if (ent.Comp.NetSyncEnabled)
            RefreshChargeRate(ent.Owner);

        UpdateActiveRecharger(ent);
    }

    private void OnRechargerRemove(Entity<BatterySelfRechargerComponent> ent, ref ComponentRemove args)
    {
        if (_activeRechargerQuery.TryComp(ent, out var active) && active.LifeStage <= ComponentLifeStage.Running)
            RemCompDeferred<ActiveBatteryRechargerComponent>(ent);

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
