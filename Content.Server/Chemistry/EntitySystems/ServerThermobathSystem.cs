using System.Diagnostics.CodeAnalysis;
using Content.Server.Temperature.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Power.Components;
using Content.Shared.Temperature.Components;
using Content.Shared.Temperature.HeatContainer;
using Robust.Shared.Prototypes;

namespace Content.Server.Chemistry.EntitySystems;

public sealed partial class ServerThermobathSystem : ThermobathSystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private ThermoregulatorSystem _thermoregulator = default!;

    [SubscribeLocalEvent]
    private void OnThermoregulatorControl(Entity<ThermobathComponent> ent, ref ThermoregulatorControlEvent args)
    {
        args.TargetTemperature = ent.Comp.Setpoint;

        if (!TryComp<ThermoregulatorComponent>(ent, out var regulator) || !CanRegulate(ent))
            return;

        var dt = (float) regulator.UpdateInterval.TotalSeconds;
        if (ent.Comp.Mode != ThermobathMode.Heating)
            args.MinEnergy = -Math.Max(0f, ent.Comp.CoolingPower) * dt;

        if (ent.Comp.Mode != ThermobathMode.Cooling)
            args.MaxEnergy = Math.Max(0f, ent.Comp.HeatingPower) * dt;
    }

    protected override void OnControlChanged(Entity<ThermobathComponent> ent)
    {
        _thermoregulator.RefreshActiveMode(ent.Owner);
    }

    private bool CanRegulate(EntityUid uid)
    {
        SharedApcPowerReceiverComponent? receiver = null;
        if (!_power.ResolveApc(uid, ref receiver))
            return true;

        return receiver.Powered && !receiver.PowerDisabled;
    }

    [SubscribeLocalEvent]
    private void OnThermoregulatorUpdated(Entity<ThermobathComponent> ent, ref ThermoregulatorUpdatedEvent args)
    {
        var thermoregulator = args.Thermoregulator;
        if (!TryGetSolutionFromContainer(ent, out var soln))
            return;

        var solution = soln.Value.Comp.Solution;
        if (solution.Volume <= 0)
            return;

        // TODO: Replace this with HeatContainerQuerySystem once #45554 is merged.
        var solutionHeatContainer = new HeatContainer(solution.GetHeatCapacity(_proto), solution.Temperature);
        _thermoregulator.ConductHeatWith((ent, thermoregulator), ref solutionHeatContainer);
        _solutionContainer.SetTemperature(soln.Value, solutionHeatContainer.Temperature);
    }

    [SubscribeLocalEvent]
    private void OnThermoregulatorActiveModeChanged(Entity<ThermobathComponent> ent, ref ThermoregulatorActiveModeChangedEvent args)
    {
        UpdateAppearance(ent, args.Thermoregulator);
    }

    private bool TryGetSolutionFromContainer(
        Entity<ThermobathComponent> ent,
        [NotNullWhen(true)] out Entity<SolutionComponent>? soln)
    {
        var beaker = _itemSlots.GetItemOrNull(ent.Owner, ThermobathComponent.BeakerSlotId);
        if (beaker != null)
            return _solutionContainer.TryGetFitsInDispenser(beaker.Value, out soln, out _);

        soln = null;
        return false;
    }
}
