using System.Diagnostics.CodeAnalysis;
using Content.Shared.Chemistry.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Temperature.Components;
using JetBrains.Annotations;
using Robust.Shared.Containers;

namespace Content.Shared.Chemistry.EntitySystems;

/// <summary>
/// Handles thermobath settings, UI messages and appearance data.
/// </summary>
public abstract partial class ThermobathSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private PowerStateSystem _powerState = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;

    /// <summary>
    /// Sets the target temperature and switches to manual mode.
    /// </summary>
    [PublicAPI]
    public void SetSetpoint(Entity<ThermobathComponent?> ent, float setpoint)
    {
        if (!float.IsFinite(setpoint) || !Resolve(ent, ref ent.Comp))
            return;

        var clampedSetpoint = Math.Clamp(setpoint, ent.Comp.MinTemperature, ent.Comp.MaxTemperature);
        if (ent.Comp.Mode == ThermobathMode.Manual && MathHelper.CloseTo(ent.Comp.Setpoint, clampedSetpoint))
            return;

        ent.Comp.Setpoint = clampedSetpoint;
        ent.Comp.Mode = ThermobathMode.Manual;
        Dirty(ent.Owner, ent.Comp);
        OnControlChanged((ent.Owner, ent.Comp));
    }

    /// <summary>
    /// Sets the thermobath's temperature preset.
    /// </summary>
    [PublicAPI]
    public void SetMode(Entity<ThermobathComponent?> ent, ThermobathMode mode)
    {
        if (!Enum.IsDefined(mode) || !Resolve(ent, ref ent.Comp))
            return;

        var setpoint = mode switch
        {
            ThermobathMode.Min => ent.Comp.MinTemperature,
            ThermobathMode.Max => ent.Comp.MaxTemperature,
            _ => ent.Comp.Setpoint
        };

        if (ent.Comp.Mode == mode && MathHelper.CloseTo(ent.Comp.Setpoint, setpoint))
            return;

        ent.Comp.Mode = mode;
        ent.Comp.Setpoint = setpoint;
        Dirty(ent.Owner, ent.Comp);
        OnControlChanged((ent.Owner, ent.Comp));
    }

    /// <summary>
    /// Returns whether the thermobath is switched on and powered.
    /// </summary>
    public bool IsRunning(Entity<PowerStateComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) &&
               _powerState.GetWorkingState(ent) &&
               _power.IsPowered(ent.Owner);
    }

    protected virtual void OnControlChanged(Entity<ThermobathComponent> ent) { }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<ThermobathComponent> ent, ref ComponentStartup args)
    {
        UpdateAppearance(ent);
    }

    [SubscribeLocalEvent]
    private void OnEntInsertedIntoContainer(Entity<ThermobathComponent> ent, ref EntInsertedIntoContainerMessage args) =>
        OnContainerModified(ent, args);

    [SubscribeLocalEvent]
    private void OnEntRemovedFromContainer(Entity<ThermobathComponent> ent, ref EntRemovedFromContainerMessage args) =>
        OnContainerModified(ent, args);

    private void OnContainerModified(Entity<ThermobathComponent> ent, ContainerModifiedMessage args)
    {
        if (args.Container.ID == ThermobathComponent.BeakerSlotId)
            UpdateState(ent);
    }

    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<ThermobathComponent> ent, ref PowerChangedEvent args)
    {
        OnRunningChanged(ent);
    }

    [SubscribeLocalEvent]
    private void OnTurnedOnStateChanged(Entity<ThermobathComponent> ent, ref TurnedOnStateChanged args)
    {
        OnRunningChanged(ent);
    }

    private void OnRunningChanged(Entity<ThermobathComponent> ent)
    {
        OnControlChanged(ent);
        UpdateState(ent);
    }

    [SubscribeLocalEvent]
    private void OnSetpointChangeMessage(Entity<ThermobathComponent> ent, ref ThermobathSetpointChangedMessage args)
    {
        SetSetpoint(ent.AsNullable(), args.Setpoint);
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnModeChangeMessage(Entity<ThermobathComponent> ent, ref ThermobathModeChangedMessage args)
    {
        SetMode(ent.AsNullable(), args.Mode);
        UpdateUi(ent);
    }

    /// <summary>
    /// Returns whether a beaker is inserted.
    /// </summary>
    public bool HasBeaker(EntityUid uid) => _itemSlots.GetItemOrNull(uid, ThermobathComponent.BeakerSlotId) != null;

    /// <summary>
    /// Gets the solution of the inserted beaker.
    /// </summary>
    public bool TryGetBeakerSolution(EntityUid uid, [NotNullWhen(true)] out Entity<SolutionComponent>? soln)
    {
        var beaker = _itemSlots.GetItemOrNull(uid, ThermobathComponent.BeakerSlotId);
        if (beaker != null)
            return _solutionContainer.TryGetFitsInDispenser(beaker.Value, out soln, out _);

        soln = null;
        return false;
    }

    private void UpdateState(Entity<ThermobathComponent> ent)
    {
        UpdateUi(ent);
        UpdateAppearance(ent);
    }

    protected void UpdateAppearance(
        Entity<ThermobathComponent> ent,
        ThermoregulatorComponent? thermoregulator = null)
    {
        var isRunning = IsRunning(ent.Owner);
        thermoregulator ??= CompOrNull<ThermoregulatorComponent>(ent);

        var activeMode = isRunning
            ? thermoregulator?.ActiveMode ?? ThermoregulatorActiveMode.Idle
            : ThermoregulatorActiveMode.Idle;

        var hasBeaker = HasBeaker(ent);
        var lidState = ThermobathLidState.Open;
        if (hasBeaker)
        {
            lidState = activeMode switch
            {
                ThermoregulatorActiveMode.Heating => ThermobathLidState.Heating,
                ThermoregulatorActiveMode.Cooling => ThermobathLidState.Cooling,
                _ => ThermobathLidState.Idle
            };
        }

        _appearance.SetData(ent, ThermobathVisuals.HasBeaker, hasBeaker);
        _appearance.SetData(ent, ThermobathVisuals.Lid, lidState);
        _appearance.SetData(ent, ThermobathVisuals.ActiveMode, activeMode);
    }

    protected virtual void UpdateUi(Entity<ThermobathComponent> ent) { }
}
