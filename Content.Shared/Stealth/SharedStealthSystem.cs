using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Overlays;
using Content.Shared.Stealth.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Timing;

namespace Content.Shared.Stealth;

public abstract partial class SharedStealthSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InStealthComponent, ComponentGetState>(OnStealthGetState);
        SubscribeLocalEvent<InStealthComponent, ComponentHandleState>(OnStealthHandleState);
        SubscribeLocalEvent<StealthOnMoveComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<StealthOnMoveComponent, GetVisibilityModifiersEvent>(OnGetVisibilityModifiers);
        SubscribeLocalEvent<InStealthComponent, EntityPausedEvent>(OnPaused);
        SubscribeLocalEvent<InStealthComponent, EntityUnpausedEvent>(OnUnpaused);
        SubscribeLocalEvent<InStealthComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<InStealthComponent, ExamineAttemptEvent>(OnExamineAttempt);
        SubscribeLocalEvent<InStealthComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<InStealthComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    [SubscribeLocalEvent]
    private void OnInStealthInit(Entity<StealthComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Innate)
            RefreshStealth(ent);
    }

    private void OnExamineAttempt(EntityUid uid, InStealthComponent component, ExamineAttemptEvent args)
    {
        if (!component.Enabled || GetVisibility(uid, component) > component.ExamineThreshold)
            return;

        // Don't block examine for owner or children of the cloaked entity.
        // Containers and the like should already block examining, so not bothering to check for occluding containers.
        var source = args.Examiner;
        do
        {
            if (source == uid)
                return;
            source = Transform(source).ParentUid;
        }
        while (source.IsValid());

        args.Cancel();
    }

    private void OnExamined(EntityUid uid, InStealthComponent component, ExaminedEvent args)
    {
        if (component.Enabled)
            args.PushMarkup(Loc.GetString(component.ExaminedDesc, ("target", uid)));
    }

    public virtual void SetEnabled(EntityUid uid, bool value, InStealthComponent? component = null)
    {
        if (!Resolve(uid, ref component, false) || component.Enabled == value)
            return;

        component.Enabled = value;
        Dirty(uid, component);
    }

    private void OnMobStateChanged(EntityUid uid, InStealthComponent component, MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
        {
            component.Enabled = component.EnabledOnDeath;
        }
        else
        {
            component.Enabled = true;
        }

        Dirty(uid, component);
    }

    private void OnPaused(EntityUid uid, InStealthComponent component, ref EntityPausedEvent args)
    {
        component.LastVisibility = GetVisibility(uid, component);
        component.LastUpdated = null;
        Dirty(uid, component);
    }

    private void OnUnpaused(EntityUid uid, InStealthComponent component, ref EntityUnpausedEvent args)
    {
        component.LastUpdated = _timing.CurTime;
        Dirty(uid, component);
    }

    protected virtual void OnInit(EntityUid uid, InStealthComponent component, ComponentInit args)
    {
        if (component.LastUpdated != null || Paused(uid))
            return;

        component.LastUpdated = _timing.CurTime;
    }

    private void OnStealthGetState(EntityUid uid, InStealthComponent component, ref ComponentGetState args)
    {
        args.State = new InStealthComponentState(component.LastVisibility, component.LastUpdated, component.Enabled, component.ShimmerFrequency);
    }

    private void OnStealthHandleState(EntityUid uid, InStealthComponent component, ref ComponentHandleState args)
    {
        if (args.Current is not InStealthComponentState cast)
            return;

        SetEnabled(uid, cast.Enabled, component);
        component.LastVisibility = cast.Visibility;
        component.LastUpdated = cast.LastUpdated;
        component.ShimmerFrequency = cast.ShimmerFrequency;
    }

    private void OnMove(EntityUid uid, StealthOnMoveComponent component, ref MoveEvent args)
    {
        if (_timing.ApplyingState)
            return;

        if (args.NewPosition.EntityId != args.OldPosition.EntityId)
            return;

        var delta = component.MovementVisibilityRate * (args.NewPosition.Position - args.OldPosition.Position).Length();
        ModifyVisibility(uid, delta);
    }

    private void OnGetVisibilityModifiers(EntityUid uid, StealthOnMoveComponent component, GetVisibilityModifiersEvent args)
    {
        var mod = args.SecondsSinceUpdate * component.PassiveVisibilityRate;
        args.FlatModifier += mod;
    }

    /// <summary>
    /// Modifies the visibility based on the delta provided.
    /// </summary>
    /// <param name="delta">The delta to be used in visibility calculation.</param>
    public void ModifyVisibility(EntityUid uid, float delta, InStealthComponent? component = null)
    {
        if (delta == 0 || !Resolve(uid, ref component))
            return;

        if (component.LastUpdated != null)
        {
            component.LastVisibility = GetVisibility(uid, component);
            component.LastUpdated = _timing.CurTime;
        }

        component.LastVisibility = Math.Clamp(component.LastVisibility + delta, component.MinVisibility, component.MaxVisibility);
        Dirty(uid, component);
    }

    /// <summary>
    /// Sets the visibility directly with no modifications
    /// </summary>
    /// <param name="value">The value to set the visibility to. -1 is fully invisible, 1 is fully visible</param>
    public void SetVisibility(EntityUid uid, float value, InStealthComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        component.LastVisibility = Math.Clamp(value, component.MinVisibility, component.MaxVisibility);
        if (component.LastUpdated != null)
            component.LastUpdated = _timing.CurTime;

        Dirty(uid, component);
    }

    /// <summary>
    /// Gets the current visibility from the <see cref="StealthComponent"/>
    /// Use this instead of getting LastVisibility from the component directly.
    /// </summary>
    /// <returns>Returns a calculation that accounts for any stealth change that happened since last update, otherwise
    /// returns based on if it can resolve the component. Note that the returned value may be larger than the components
    /// maximum stealth value if it is currently disabled.</returns>
    public float GetVisibility(EntityUid uid, InStealthComponent? component = null)
    {
        if (!Resolve(uid, ref component) || !component.Enabled)
            return 1;

        if (component.LastUpdated == null)
            return component.LastVisibility;

        var deltaTime = _timing.CurTime - component.LastUpdated.Value;

        var ev = new GetVisibilityModifiersEvent(uid, component, (float) deltaTime.TotalSeconds, 0f);
        RaiseLocalEvent(uid, ev, false);

        return Math.Clamp(component.LastVisibility + ev.FlatModifier, component.MinVisibility, component.MaxVisibility);
    }

    /// <summary>
    ///     Used to run through any stealth effecting components on the entity.
    /// </summary>
    private sealed class GetVisibilityModifiersEvent : EntityEventArgs
    {
        public readonly InStealthComponent Stealth;
        public readonly float SecondsSinceUpdate;

        /// <summary>
        ///     Calculate this and add to it. Do not divide, multiply, or overwrite.
        ///     The sum will be added to the stealth component's visibility.
        /// </summary>
        public float FlatModifier;

        public GetVisibilityModifiersEvent(EntityUid uid, InStealthComponent stealth, float secondsSinceUpdate, float flatModifier)
        {
            Stealth = stealth;
            SecondsSinceUpdate = secondsSinceUpdate;
            FlatModifier = flatModifier;
        }
    }

    public void RefreshStealth(EntityUid uid)
    {
        var ev = new RefreshStealthEvent();
        RaiseLocalEvent(uid, ref ev);

        if (ev.Entities.Count > 0 && GetBestStealthValues(uid, ev.Entities) is { } best)
        {
            AddComp(uid, best);
        }
        else
            RemCompDeferred<InStealthComponent>(uid);
    }

    private StealthComponent? GetBestStealthValues(EntityUid target, List<Entity<StealthComponent>> list)
    {
        if (list.Count == 0)
            return null;

        var bestValues = new StealthComponent();

        foreach (var ent in list)
        {
            var comp = ent.Comp;

            if (!comp.Enabled)
                continue;

            if (!comp.EnabledOnDeath && _mobState.IsDead(target))
                continue;

            bestValues.ExamineThreshold = bestValues.ExamineThreshold < comp.ExamineThreshold ? bestValues.ExamineThreshold : comp.ExamineThreshold;
            bestValues.MinVisibility = bestValues.MinVisibility < comp.MinVisibility ? bestValues.MinVisibility : comp.MinVisibility;
            bestValues.MaxVisibility = bestValues.MaxVisibility < comp.MaxVisibility ? bestValues.MaxVisibility : comp.MaxVisibility;
            bestValues.ShimmerFrequency = bestValues.ShimmerFrequency < comp.ShimmerFrequency ? bestValues.ShimmerFrequency : comp.ShimmerFrequency;
        }

        return bestValues;
    }

    [ByRefEvent]
    public record struct RefreshStealthEvent(EntityUid Target) : IInventoryRelayEvent
    {
        public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;
        public List<Entity<StealthComponent>> Entities = new();
    }
}
