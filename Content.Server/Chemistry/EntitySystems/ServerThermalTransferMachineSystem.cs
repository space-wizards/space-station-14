using Content.Server.Temperature.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Temperature.Components;
using Content.Shared.Temperature.HeatContainer;
using Robust.Shared.Prototypes;

namespace Content.Server.Chemistry.EntitySystems;

/// <inheritdoc/>
public sealed partial class ServerThermalTransferMachineSystem : ThermalTransferMachineSystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private ThermoregulatorSystem _thermoregulator = default!;

    [Dependency] private EntityQuery<ThermoregulatorComponent> _thermoregulatorQuery;

    /// <summary> Propagates currently set values. </summary>
    [SubscribeLocalEvent]
    private void OnThermoregulatorControl(Entity<ThermalTransferMachineComponent> ent, ref ThermoregulatorControlEvent args)
    {
        args.TargetTemperature = ent.Comp.Setpoint;
        args.MinEnergy = ent.Comp.MinEnergy;
        args.MaxEnergy = ent.Comp.MaxEnergy;
    }

    /// <summary> Executes heat conversion form entity to solution inside. </summary>
    [SubscribeLocalEvent]
    private void OnThermoregulatorUpdated(Entity<ThermalTransferMachineComponent> ent, ref ThermoregulatorUpdatedEvent args)
    {
        if (!TryGetBeakerSolution(ent, out var soln))
            return;

        var solution = soln.Value.Comp.Solution;
        if (solution.Volume <= 0)
            return;

        // TODO: Replace this with HeatContainerQuerySystem once #45554 is merged.
        var solutionHeatContainer = new HeatContainer(solution.GetHeatCapacity(_proto), solution.Temperature);
        _thermoregulator.ConductHeatWith((ent, args.Thermoregulator), ref solutionHeatContainer);
        _solutionContainer.SetTemperature(soln.Value, solutionHeatContainer.Temperature);
    }

    [SubscribeLocalEvent]
    private void OnThermoregulatorActiveModeChanged(Entity<ThermalTransferMachineComponent> ent, ref ThermoregulatorActiveModeChangedEvent args)
    {
        UpdateAppearance(ent, args.Thermoregulator);
    }

    /// <inheritdoc/>
    protected override void OnControlChanged(Entity<ThermalTransferMachineComponent> ent)
    {
        UpdateEnergyLimits(ent);
        _thermoregulator.RefreshActiveMode(ent.Owner);
    }

    private void UpdateEnergyLimits(Entity<ThermalTransferMachineComponent> ent)
    {
        if (!_thermoregulatorQuery.TryComp(ent, out var regulator) || !IsRunning(ent.Owner))
        {
            ent.Comp.MinEnergy = 0f;
            ent.Comp.MaxEnergy = 0f;
            return;
        }

        var dt = (float) regulator.UpdateInterval.TotalSeconds;
        ent.Comp.MinEnergy = -Math.Max(0f, ent.Comp.CoolingPower) * dt;
        ent.Comp.MaxEnergy = Math.Max(0f, ent.Comp.HeatingPower) * dt;
    }
}
