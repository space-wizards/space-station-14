using System.Diagnostics.CodeAnalysis;
using Content.Shared.Administration.Logs;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Emag.Components;
using Content.Shared.Examine;
using Content.Shared.Lock;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Power;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Shared.Silicons.RestorationConsole;

/// <summary>
/// This system is used to handle the actions of Silicon Restoration Consoles.
/// These consoles can be used to revive dead station AIs, or destroy them.
/// </summary>
public abstract partial class SharedSiliconRestorationConsoleSystem : EntitySystem
{
    [Dependency] private readonly SharedUserInterfaceSystem _userInterface = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedSiliconLawSystem _siliconLaw = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly ISharedAdminLogManager _adminLogger = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiliconRestorationConsoleComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<SiliconRestorationConsoleComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<SiliconRestorationConsoleComponent, LockToggledEvent>(OnLockToggle);
        SubscribeLocalEvent<SiliconRestorationConsoleComponent, SiliconRestorationConsoleMessage>(OnMessage);
        SubscribeLocalEvent<SiliconRestorationConsoleComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<SiliconRestorationConsoleComponent, ExaminedEvent>(OnExamined);

        SubscribeLocalEvent<StationAiCustomizationComponent, StationAiCustomizationStateChanged>(OnStationAiCustomizationStateChanged);
        SubscribeLocalEvent<StationAiCustomizationComponent, EntGotInsertedIntoContainerMessage>(OnGotInserted);
        SubscribeLocalEvent<StationAiCustomizationComponent, EntGotRemovedFromContainerMessage>(OnGotRemoved);
        SubscribeLocalEvent<BorgBrainComponent, EntGotInsertedIntoContainerMessage>(OnGotInserted);
        SubscribeLocalEvent<BorgBrainComponent, EntGotRemovedFromContainerMessage>(OnGotRemoved);
    }

    private void OnGotInserted<TComp>(Entity<TComp> ent, ref EntGotInsertedIntoContainerMessage args) where TComp : IComponent
    {
        var holder = args.Container.Owner;
        if (!HasComp<StationAiHolderComponent>(holder))
            return;

        if (_container.TryGetOuterContainer(holder, Transform(holder), out var consoleContainer) &&
            TryComp<SiliconRestorationConsoleComponent>(consoleContainer.Owner, out var siliconRestorationConsole))
        {
            if (TryGetTarget((consoleContainer.Owner, siliconRestorationConsole), out var target))
            {
                siliconRestorationConsole.ActionTarget = target;
            }

            Dirty(consoleContainer.Owner, siliconRestorationConsole);
            UpdateAppearance((consoleContainer.Owner, siliconRestorationConsole));

            if (_userInterface.TryGetOpenUi(consoleContainer.Owner, SiliconRestorationConsoleUiKey.Key, out var bui))
                bui.Update<SiliconRestorationConsoleBoundUserInterfaceState>();
        }
    }

    private void OnGotRemoved<TComp>(Entity<TComp> ent, ref EntGotRemovedFromContainerMessage args) where TComp : IComponent
    {
        var holder = args.Container.Owner;
        if (!HasComp<StationAiHolderComponent>(holder))
            return;

        if (_container.TryGetOuterContainer(holder, Transform(holder), out var consoleContainer) &&
            TryComp<SiliconRestorationConsoleComponent>(consoleContainer.Owner, out var siliconRestorationConsole))
        {
            if (TryGetTarget((consoleContainer.Owner, siliconRestorationConsole), out var target))
            {
                siliconRestorationConsole.ActionTarget = target;
            }
            else
            {
                siliconRestorationConsole.ActionTarget = null;
                StopAction((consoleContainer.Owner, siliconRestorationConsole));
            }

            Dirty(consoleContainer.Owner, siliconRestorationConsole);
            UpdateAppearance((consoleContainer.Owner, siliconRestorationConsole));

            if (_userInterface.TryGetOpenUi(consoleContainer.Owner, SiliconRestorationConsoleUiKey.Key, out var bui))
                bui.Update<SiliconRestorationConsoleBoundUserInterfaceState>();
        }
    }

    private void OnInserted(Entity<SiliconRestorationConsoleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.StationAiHolderSlot)
            return;

        if (TryGetTarget(ent, out var target))
        {
            ent.Comp.ActionTarget = target;
        }
        else
        {
            ent.Comp.ActionTarget = null;
        }

        Dirty(ent);
        UpdateAppearance(ent);

        if (_userInterface.TryGetOpenUi(ent.Owner, SiliconRestorationConsoleUiKey.Key, out var bui))
            bui.Update<SiliconRestorationConsoleBoundUserInterfaceState>();
    }

    private void OnRemoved(Entity<SiliconRestorationConsoleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.StationAiHolderSlot)
            return;

        ent.Comp.ActionTarget = null;
        Dirty(ent);

        StopAction(ent);

        if (_userInterface.TryGetOpenUi(ent.Owner, SiliconRestorationConsoleUiKey.Key, out var bui))
            bui.Update<SiliconRestorationConsoleBoundUserInterfaceState>();
    }

    private void OnLockToggle(Entity<SiliconRestorationConsoleComponent> ent, ref LockToggledEvent args)
    {
        if (_userInterface.TryGetOpenUi(ent.Owner, SiliconRestorationConsoleUiKey.Key, out var bui))
            bui.Update<SiliconRestorationConsoleBoundUserInterfaceState>();
    }

    private void OnMessage(Entity<SiliconRestorationConsoleComponent> ent, ref SiliconRestorationConsoleMessage args)
    {
        if (TryComp<LockComponent>(ent, out var lockable) && lockable.Locked)
            return;

        switch (args.Action)
        {
            case SiliconRestorationConsoleAction.Eject:
                EjectStationAiHolder(ent, args.Actor);
                break;
            case SiliconRestorationConsoleAction.Repair:
                RepairStationAi(ent, args.Actor);
                break;
            case SiliconRestorationConsoleAction.Purge:
                PurgeStationAi(ent, args.Actor);
                break;
            case SiliconRestorationConsoleAction.LawReset:
                LawResetStationAi(ent, args.Actor);
                break;
            case SiliconRestorationConsoleAction.Cancel:
                CancelAction(ent, args.Actor);
                break;
        }
    }

    private void OnPowerChanged(Entity<SiliconRestorationConsoleComponent> ent, ref PowerChangedEvent args)
    {
        if (args.Powered)
            return;

        StopAction(ent);
    }

    private void OnExamined(Entity<SiliconRestorationConsoleComponent> ent, ref ExaminedEvent args)
    {
        var message = TryGetStationAiHolder(ent, out var holder) ?
            Loc.GetString("silicon-restoration-console-examination-station-ai-holder-present", ("holder", Name(holder.Value))) :
            Loc.GetString("silicon-restoration-console-examination-station-ai-holder-absent");

        args.PushMarkup(message);
    }

    private void OnStationAiCustomizationStateChanged(Entity<StationAiCustomizationComponent> ent, ref StationAiCustomizationStateChanged args)
    {
        if (_container.TryGetOuterContainer(ent, Transform(ent), out var outerContainer) &&
            TryComp<SiliconRestorationConsoleComponent>(outerContainer.Owner, out var siliconRestorationConsole))
        {
            Dirty(outerContainer.Owner, siliconRestorationConsole);
            UpdateAppearance((outerContainer.Owner, siliconRestorationConsole));
        }
    }

    private void EjectStationAiHolder(Entity<SiliconRestorationConsoleComponent> ent, EntityUid user)
    {
        if (!TryComp<ItemSlotsComponent>(ent, out var slots))
            return;

        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.StationAiHolderSlot, out var holderSlot))
            return;

        if (_itemSlots.TryEjectToHands(ent, holderSlot, user, true))
            _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} ejected a station AI holder from silicon restoration console ({ToPrettyString(ent.Owner)})");
    }

    private void RepairStationAi(Entity<SiliconRestorationConsoleComponent> ent, EntityUid user)
    {
        if (ent.Comp.ActionTarget == null)
            return;

        _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} started a repair of {ToPrettyString(ent.Comp.ActionTarget)} using a silicon restoration console ({ToPrettyString(ent.Owner)})");
        StartAction(ent, SiliconRestorationConsoleAction.Repair);
    }

    private void PurgeStationAi(Entity<SiliconRestorationConsoleComponent> ent, EntityUid user)
    {
        if (ent.Comp.ActionTarget == null)
            return;

        _adminLogger.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} started a purge of {ToPrettyString(ent.Comp.ActionTarget)} using {ToPrettyString(ent.Owner)}");
        StartAction(ent, SiliconRestorationConsoleAction.Purge);
    }

    private void LawResetStationAi(Entity<SiliconRestorationConsoleComponent> ent, EntityUid user)
    {
        if (ent.Comp.ActionTarget == null)
            return;

        _adminLogger.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} started a law reset of {ToPrettyString(ent.Comp.ActionTarget)} using {ToPrettyString(ent.Owner)}");
        StartAction(ent, SiliconRestorationConsoleAction.LawReset);
    }

    private void CancelAction(Entity<SiliconRestorationConsoleComponent> ent, EntityUid user)
    {
        if (!IsActionInProgress(ent))
            return;

        _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} canceled operation involving {ToPrettyString(ent.Comp.ActionTarget)} and {ToPrettyString(ent.Owner)} ({ent.Comp.ActionType} action)");
        StopAction(ent);
    }

    /// <summary>
    /// Initiates an action upon a target entity by the specified console.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <param name="actionType">The action to be enacted on the target.</param>
    public void StartAction(Entity<SiliconRestorationConsoleComponent> ent, SiliconRestorationConsoleAction actionType)
    {
        if (IsActionInProgress(ent))
        {
            StopAction(ent);
        }

        if (IsTargetValid(ent, actionType))
        {
            if (TryGetTarget(ent, out var target))
                ent.Comp.ActionTarget = target;

            var duration = actionType switch
            {
                SiliconRestorationConsoleAction.Repair => ent.Comp.RepairDuration,
                SiliconRestorationConsoleAction.Purge => ent.Comp.PurgeDuration,
                SiliconRestorationConsoleAction.LawReset => ent.Comp.LawResetDuration,
                _ => ent.Comp.PurgeDuration
            };

            ent.Comp.ActionType = actionType;
            ent.Comp.ActionStartTime = _timing.CurTime;
            ent.Comp.ActionEndTime = _timing.CurTime + duration;
            ent.Comp.CurrentActionStage = 0;
            Dirty(ent);
        }

        UpdateAppearance(ent);
    }

    /// <summary>
    /// Updates the current action being conducted by the specified console.
    /// </summary>
    /// <param name="ent">The console.</param>
    private void UpdateAction(Entity<SiliconRestorationConsoleComponent> ent)
    {
        if (IsActionInProgress(ent))
        {
            if (ent.Comp.ActionTarget == null)
            {
                StopAction(ent);
                return;
            }

            if (_timing.CurTime >= ent.Comp.ActionEndTime)
            {
                FinalizeAction(ent);
                return;
            }

            var currentStage = CalculateActionStage(ent);

            if (currentStage != ent.Comp.CurrentActionStage)
            {
                ent.Comp.CurrentActionStage = currentStage;
                Dirty(ent);
            }
        }

        UpdateAppearance(ent);
    }

    /// <summary>
    /// Terminates any action being conducted by the specified console.
    /// </summary>
    /// <param name="ent">The console.</param>
    public void StopAction(Entity<SiliconRestorationConsoleComponent> ent)
    {
        ent.Comp.ActionType = SiliconRestorationConsoleAction.None;
        Dirty(ent);

        UpdateAppearance(ent);
    }

    /// <summary>
    /// Finalizes the action being conducted by the specified console
    /// (i.e., repairing or purging a target).
    /// </summary>
    /// <param name="ent">The console.</param>
    public virtual void FinalizeAction(Entity<SiliconRestorationConsoleComponent> ent)
    {
        if (IsActionInProgress(ent) && ent.Comp.ActionTarget != null)
        {
            switch (ent.Comp.ActionType)
            {
                case SiliconRestorationConsoleAction.Repair:
                    _mobState.ChangeMobState(ent.Comp.ActionTarget.Value, MobState.Alive);
                    break;

                case SiliconRestorationConsoleAction.Purge:
                    if (!TryGetStationAiHolder(ent, out var holder))
                        break;

                    var target = ent.Comp.ActionTarget.Value;
                    _container.RemoveEntity(holder.Value, target, force: true);

                    QueueDel(target);

                    ent.Comp.ActionTarget = null;
                    Dirty(ent);
                    break;

                case SiliconRestorationConsoleAction.LawReset:
                    if (!TryComp<SiliconLawProviderComponent>(ent.Comp.ActionTarget, out var provider))
                        break;

                    _siliconLaw.ResetLawProvider((ent.Comp.ActionTarget.Value, provider));

                    RemComp<EmaggedComponent>(ent.Comp.ActionTarget.Value);

                    if (_mind.TryGetMind(ent.Comp.ActionTarget.Value, out var mindId, out _))
                        _siliconLaw.RemoveSubvertedSiliconRole(mindId);
                    break;
            }
        }

        StopAction(ent);
    }

    /// <summary>
    /// Updates the appearance of the specified console based on its current state.
    /// </summary>
    /// <param name="ent">The console.</param>
    private void UpdateAppearance(Entity<SiliconRestorationConsoleComponent> ent)
    {
        if (!TryComp<AppearanceComponent>(ent, out var appearance))
            return;

        if (IsActionInProgress(ent))
        {
            var currentStage = ent.Comp.ActionType + ent.Comp.CurrentActionStage.ToString();

            if (!_appearance.TryGetData(ent, SiliconRestorationConsoleVisuals.Key, out string oldStage, appearance) ||
                oldStage != currentStage)
            {
                _appearance.SetData(ent, SiliconRestorationConsoleVisuals.Key, currentStage, appearance);
            }

            return;
        }

        var target = ent.Comp.ActionTarget;
        var state = StationAiState.Empty;

        if (TryComp<StationAiCustomizationComponent>(target, out var customization) && !EntityManager.IsQueuedForDeletion(target.Value))
        {
            state = customization.State;
        }
        else if (target != null && !EntityManager.IsQueuedForDeletion(target.Value))
        {
            if (!(TryComp<MindContainerComponent>(target, out var mind) && mind.HasMind))
                state = StationAiState.Rebooting;
            else if (HasComp<BorgBrainComponent>(target.Value))
                state = StationAiState.Occupied;
        }

        _appearance.SetData(ent, SiliconRestorationConsoleVisuals.Key, state.ToString(), appearance);
    }

    /// <summary>
    /// Calculates the current stage of any in-progress actions.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <returns>The current stage.</returns>
    private int CalculateActionStage(Entity<SiliconRestorationConsoleComponent> ent)
    {
        var completionPercentage = (_timing.CurTime - ent.Comp.ActionStartTime) / (ent.Comp.ActionEndTime - ent.Comp.ActionStartTime);

        return (int)(completionPercentage * ent.Comp.ActionStageCount);
    }

    /// <summary>
    /// Try to find a valid target being stored inside the specified console.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <param name="target">The found target.</param>
    /// <returns>True if a valid target was found.</returns>
    public bool TryGetTarget(Entity<SiliconRestorationConsoleComponent> ent, [NotNullWhen(true)] out EntityUid? target)
    {
        target = null;

        if (!TryGetStationAiHolder(ent, out var holder))
            return false;

        if (_container.TryGetContainer(holder.Value, ent.Comp.StationAiMindSlot, out var stationAiMindSlot) && stationAiMindSlot.Count != 0)
        {
            var stationAi = stationAiMindSlot.ContainedEntities[0];

            if (HasComp<MobStateComponent>(stationAi))
            {
                target = stationAi;
                return !EntityManager.IsQueuedForDeletion(target.Value);
            }
        }

        if (HasComp<BorgBrainComponent>(holder))
        {
            target = holder.Value;
            return !EntityManager.IsQueuedForDeletion(target.Value);
        }

        return false;
    }

    /// <summary>
    /// Try to find a station AI holder being stored inside the specified console.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <param name="holder">The found holder.</param>
    /// <returns>True if a valid holder was found.</returns>
    public bool TryGetStationAiHolder(Entity<SiliconRestorationConsoleComponent> ent, [NotNullWhen(true)] out EntityUid? holder)
    {
        holder = null;

        if (!_container.TryGetContainer(ent, ent.Comp.StationAiHolderSlot, out var holderContainer) ||
            holderContainer.Count == 0)
        {
            return false;
        }

        holder = holderContainer.ContainedEntities[0];

        return true;
    }

    /// <summary>
    /// Determines if the specified console can act upon its action target.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <param name="actionType">The action to be enacted on the target.</param>
    /// <returns>True, if the target is valid for the specified console action.</returns>
    public bool IsTargetValid(Entity<SiliconRestorationConsoleComponent> ent, SiliconRestorationConsoleAction actionType)
    {
        if (ent.Comp.ActionTarget == null)
            return false;

        if (actionType == SiliconRestorationConsoleAction.Purge)
            return true;

        if (actionType == SiliconRestorationConsoleAction.LawReset)
            return HasComp<SiliconLawProviderComponent>(ent.Comp.ActionTarget);

        if (actionType == SiliconRestorationConsoleAction.Repair &&
            _mobState.IsDead(ent.Comp.ActionTarget.Value))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns whether an station AI holder is inserted into the specified console.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <returns>True if a station AI holder is inserted.</returns>
    public bool IsStationAiHolderInserted(Entity<SiliconRestorationConsoleComponent> ent)
    {
        return TryGetStationAiHolder(ent, out var _);
    }

    /// <summary>
    /// Returns whether the specified console has an action in progress.
    /// </summary>
    /// <param name="ent">The console.</param>
    /// <returns>Ture, if an action is in progress.</returns>
    public bool IsActionInProgress(Entity<SiliconRestorationConsoleComponent> ent)
    {
        return ent.Comp.ActionType != SiliconRestorationConsoleAction.None;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = AllEntityQuery<SiliconRestorationConsoleComponent>();

        while (query.MoveNext(out var uid, out var siliconRestorationConsole))
        {
            var ent = (uid, siliconRestorationConsole);

            if (!IsActionInProgress(ent))
                continue;

            UpdateAction(ent);
        }
    }
}
