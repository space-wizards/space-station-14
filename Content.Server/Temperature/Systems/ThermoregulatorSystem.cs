using Content.Shared.Temperature.Components;
using Content.Shared.Temperature.HeatContainer;
using Robust.Shared.Timing;

namespace Content.Server.Temperature.Systems;

/// <summary>
/// Handles simple device that regulates temperature by heating or cooling itself to a target temperature.
/// </summary>
public sealed partial class ThermoregulatorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [Dependency] private EntityQuery<ThermoregulatorComponent> _thermoregulatorQuery;

    /// <summary> Primes up internal update timer. </summary>
    [SubscribeLocalEvent]
    private void OnMapInit(Entity<ThermoregulatorComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.UpdateInterval;
    }

    /// <inheritdoc/>>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ThermoregulatorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (curTime < comp.NextUpdate)
                continue;

            UpdateThermoregulator((uid, comp));
            comp.NextUpdate += comp.UpdateInterval;
        }
    }

    /// <summary>
    /// Conducts heat between the thermoregulator and another heat container.
    /// </summary>
    public void ConductHeatWith(
        Entity<ThermoregulatorComponent?> ent,
        ref HeatContainer otherHeatContainer
    )
    {
        if (!_thermoregulatorQuery.Resolve(ent, ref ent.Comp))
            return;

        HeatContainerHelpers.ConductHeat(
            ref ent.Comp,
            ref otherHeatContainer,
            (float) ent.Comp.UpdateInterval.TotalSeconds,
            ent.Comp.ThermalConductance
        );
    }

    /// <summary>
    /// Recalculates the active mode after the target or energy limits change.
    /// </summary>
    public void RefreshActiveMode(Entity<ThermoregulatorComponent?> ent)
    {
        if (!_thermoregulatorQuery.Resolve(ent, ref ent.Comp))
            return;

        var regulator = (ent.Owner, ent.Comp);
        var currentControls = GetControl(regulator);
        var targetMode = GetActiveMode(ent.Comp, currentControls);
        SetActiveMode(regulator, targetMode);
    }

    private void UpdateThermoregulator(Entity<ThermoregulatorComponent> ent)
    {
        var originalTemperature = ent.Comp.Temperature;

        var ev = new ThermoregulatorUpdatedEvent(ent.Comp);
        RaiseLocalEvent(ent, ref ev);

        var control = GetControl(ent);
        var targetMode = GetActiveMode(ent.Comp, control);
        SetActiveMode(ent, targetMode);

        var energyToSetpoint = HeatContainerHelpers.ConductHeatToTempQuery(ref ent.Comp, control.TargetTemperature);
        var energy = Math.Clamp(energyToSetpoint, control.MinEnergy, control.MaxEnergy);

        HeatContainerHelpers.AddHeat(ref ent.Comp, energy);

        if (!MathHelper.CloseTo(originalTemperature, ent.Comp.Temperature))
            Dirty(ent);
    }

    private void SetActiveMode(Entity<ThermoregulatorComponent> ent, ThermoregulatorActiveMode mode)
    {
        if (ent.Comp.ActiveMode == mode)
            return;

        ent.Comp.ActiveMode = mode;
        Dirty(ent);

        var ev = new ThermoregulatorActiveModeChangedEvent(ent.Comp);
        RaiseLocalEvent(ent, ref ev);
    }

    private ThermoregulatorControlEvent GetControl(Entity<ThermoregulatorComponent> ent)
    {
        var control = new ThermoregulatorControlEvent(ent.Comp.Temperature);
        RaiseLocalEvent(ent, ref control);
        return control;
    }

    private static ThermoregulatorActiveMode GetActiveMode(
        ThermoregulatorComponent comp,
        ThermoregulatorControlEvent control
    )
    {
        var difference = control.TargetTemperature - comp.Temperature;
        var heatingThreshold = comp.ActiveMode == ThermoregulatorActiveMode.Heating ? 0f : comp.TemperatureTolerance;
        var coolingThreshold = comp.ActiveMode == ThermoregulatorActiveMode.Cooling ? 0f : comp.TemperatureTolerance;

        if (control.MaxEnergy > 0f && difference > heatingThreshold)
            return ThermoregulatorActiveMode.Heating;

        if (control.MinEnergy < 0f && -difference > coolingThreshold)
            return ThermoregulatorActiveMode.Cooling;

        return ThermoregulatorActiveMode.Idle;
    }
}

/// <summary>
/// Raised before the thermoregulator applies heat during an update.
/// </summary>
[ByRefEvent]
public readonly record struct ThermoregulatorUpdatedEvent(ThermoregulatorComponent Thermoregulator);

/// <summary>
/// Raised when the thermoregulator's active mode changes: heating, cooling, or idle.
/// </summary>
[ByRefEvent]
public readonly record struct ThermoregulatorActiveModeChangedEvent(ThermoregulatorComponent Thermoregulator);

/// <summary>
/// Supplies the target temperature and energy limits in joules per regulator update.
/// The default limits keep the regulator idle.
/// </summary>
[ByRefEvent]
public record struct ThermoregulatorControlEvent(float TargetTemperature, float MinEnergy = 0f, float MaxEnergy = 0f);
