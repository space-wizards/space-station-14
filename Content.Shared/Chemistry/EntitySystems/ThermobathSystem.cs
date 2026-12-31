using System.Diagnostics.CodeAnalysis;
using Content.Shared.Chemistry.Components;
using Content.Shared.Containers.ItemSlots;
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
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;

    [Dependency] protected EntityQuery<ThermobathComponent> ThermobathQuery;

    #region Subscriptions
    /// <summary> Forces appearance update. </summary>
    [SubscribeLocalEvent]
    private void OnStartup(Entity<ThermobathComponent> ent, ref ComponentStartup args)
    {
        UpdateAppearance(ent);
    }

    /// <summary> Updates ui/appearance in case changes require it. </summary>
    [SubscribeLocalEvent]
    private void OnEntInsertedIntoContainer(Entity<ThermobathComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        OnContainerModified(ent, args);
    }

    /// <summary> Updates ui/appearance in case changes require it. </summary>
    [SubscribeLocalEvent]
    private void OnEntRemovedFromContainer(Entity<ThermobathComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        OnContainerModified(ent, args);
    }

    /// <summary> Forces controls update and ui/appearance update in case changes require it. </summary>
    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<ThermobathComponent> ent, ref OperatingStateChanged args)
    {
        OnRunningChanged(ent);
    }

    /// <summary> Gets <see cref="ThermobathSetpointChangedMessage.Setpoint"/> set and ui updated. </summary>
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
    #endregion

    #region Public methods
    /// <summary>
    /// Sets target temperature and forces device to use manual mode.
    /// Value to set is clamped between <see cref="ThermobathComponent.MinTemperature"/> / <see cref="ThermobathComponent.MaxTemperature"/>.
    /// </summary>
    /// <param name="ent"> Thermobath entity. </param>
    /// <param name="setpoint"> Target temperature in kelvin. Should be finite. </param>
    [PublicAPI]
    public void SetSetpoint(Entity<ThermobathComponent?> ent, float setpoint)
    {
        if (!float.IsFinite(setpoint) || !ThermobathQuery.Resolve(ent, ref ent.Comp))
            return;

        var clampedSetpoint = Math.Clamp(setpoint, ent.Comp.MinTemperature, ent.Comp.MaxTemperature);
        if (ent.Comp.TemperatureMode == ThermobathMode.Manual && MathHelper.CloseTo(ent.Comp.Setpoint, clampedSetpoint))
            return;

        ent.Comp.Setpoint = clampedSetpoint;
        ent.Comp.TemperatureMode = ThermobathMode.Manual;
        Dirty(ent);

        OnControlChanged((ent.Owner, ent.Comp));
    }

    /// <summary>
    /// Sets operating mode of thermobath - it can be <see cref="ThermobathMode.Manual"/> (gets temperature from what user was setting),
    /// <see cref="ThermobathMode.Min"/> - sets target temperature to <see cref="ThermobathComponent.MinTemperature"/> automatically
    /// or <see cref="ThermobathMode.Max"/> - sets target temperature to <see cref="ThermobathComponent.MaxTemperature"/>.
    /// </summary>
    /// <param name="ent"> Thermobath entity. </param>
    /// <param name="mode"> Desired thermobath operating mode. </param>
    [PublicAPI]
    public void SetMode(Entity<ThermobathComponent?> ent, ThermobathMode mode)
    {
        if (!Enum.IsDefined(mode) || !ThermobathQuery.Resolve(ent, ref ent.Comp))
            return;

        var setpoint = mode switch
        {
            ThermobathMode.Min => ent.Comp.MinTemperature,
            ThermobathMode.Max => ent.Comp.MaxTemperature,
            _ => ent.Comp.Setpoint
        };

        if (ent.Comp.TemperatureMode == mode && MathHelper.CloseTo(ent.Comp.Setpoint, setpoint))
            return;

        ent.Comp.Setpoint = setpoint;
        ent.Comp.TemperatureMode = mode;
        Dirty(ent);

        OnControlChanged((ent.Owner, ent.Comp));
    }

    /// <summary>
    /// Returns whether the thermobath is switched on and powered.
    /// </summary>
    public bool IsRunning(Entity<PowerStateComponent?> ent)
    {
        return _powerState.GetOperatingState(ent);
    }

    /// <summary> Returns whether a beaker is inserted. </summary>
    public bool HasBeaker(EntityUid uid)
    {
        return _itemSlots.GetItemOrNull(uid, ThermobathComponent.BeakerSlotId) != null;
    }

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

    #endregion

    /// <summary> Executed when user changes thermobath settings. </summary>
    protected virtual void OnControlChanged(Entity<ThermobathComponent> ent) { }

    /// <summary>
    /// Updates appearance data of thermobath, based on current state of controls and contents.
    /// </summary>
    protected void UpdateAppearance(
        Entity<ThermobathComponent> ent,
        ThermoregulatorComponent? thermoregulator = null
    )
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

    /// <summary> Forces update of UI controls. </summary>
    protected virtual void UpdateUi(Entity<ThermobathComponent> ent) { }

    private void OnContainerModified(Entity<ThermobathComponent> ent, ContainerModifiedMessage args)
    {
        if (args.Container.ID == ThermobathComponent.BeakerSlotId)
            UpdateState(ent);
    }

    private void OnRunningChanged(Entity<ThermobathComponent> ent)
    {
        OnControlChanged(ent);
        UpdateState(ent);
    }

    private void UpdateState(Entity<ThermobathComponent> ent)
    {
        UpdateUi(ent);
        UpdateAppearance(ent);
    }
}
