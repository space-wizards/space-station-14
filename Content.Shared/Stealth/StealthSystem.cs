using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth.Components;
using Robust.Shared.Timing;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InStealthComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<InStealthComponent, GetVisibilityModifiersEvent>(OnGetVisibilityModifiers);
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

    [SubscribeLocalEvent]
    private void OnStealthStatusApplied(Entity<StealthComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnStealthStatusRemoved(Entity<StealthComponent> ent, ref StatusEffectRemovedEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.Target);
    }

    private void OnExamineAttempt(EntityUid uid, InStealthComponent component, ExamineAttemptEvent args)
    {
        if (GetVisibility(uid, component) > component.ExamineThreshold)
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
        args.PushMarkup(Loc.GetString(component.ExaminedDesc, ("target", uid)));
    }

    public virtual void SetEnabled(EntityUid uid, bool value, StealthComponent? component = null)
    {
        if (!Resolve(uid, ref component, false) || component.Enabled == value)
            return;

        component.Enabled = value;
        Dirty(uid, component);

        if (component.Innate)
            RefreshStealth(uid);
    }

    private void OnMobStateChanged(EntityUid uid, InStealthComponent component, MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
        {
            RefreshStealth(uid);
        }
    }

    private void OnPaused(EntityUid uid, InStealthComponent component, ref EntityPausedEvent args)
    {
        component.LastVisibility = GetVisibility(uid, component);
        component.LastUpdated = null;
        DirtyField(uid, component, nameof(InStealthComponent.LastVisibility));
        DirtyField(uid, component, nameof(InStealthComponent.LastUpdated));
    }

    private void OnUnpaused(EntityUid uid, InStealthComponent component, ref EntityUnpausedEvent args)
    {
        component.LastUpdated = _timing.CurTime;
        DirtyField(uid, component, nameof(InStealthComponent.LastUpdated));
    }

    protected virtual void OnInit(EntityUid uid, InStealthComponent component, ComponentInit args)
    {
        if (component.LastUpdated != null || Paused(uid))
            return;

        component.LastUpdated = _timing.CurTime;
        DirtyField(uid, component, nameof(InStealthComponent.LastUpdated));
    }

    private void OnMove(EntityUid uid, InStealthComponent component, ref MoveEvent args)
    {
        if (_timing.ApplyingState || !component.ChangeOnMovement)
            return;

        if (args.NewPosition.EntityId != args.OldPosition.EntityId)
            return;

        var delta = component.MovementVisibilityRate * (args.NewPosition.Position - args.OldPosition.Position).Length();
        ModifyVisibility(uid, delta);
    }

    private void OnGetVisibilityModifiers(EntityUid uid, InStealthComponent component, GetVisibilityModifiersEvent args)
    {
        if (!component.ChangeOnMovement)
            return;

        var mod = args.SecondsSinceUpdate * component.PassiveVisibilityRate;
        args.FlatModifier += mod;
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref RefreshStealthEvent args)
    {
        if (!ent.Comp.Enabled)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Target))
            return;

        args.Entities.Add(ent);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref StatusEffectRelayedEvent<RefreshStealthEvent> args)
    {
        if (!ent.Comp.Enabled)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Args.Target))
            return;

        args.Args.Entities.Add(ent);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref InventoryRelayedEvent<RefreshStealthEvent> args)
    {
        if (!ent.Comp.Enabled)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Args.Target))
            return;

        args.Args.Entities.Add(ent);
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
        DirtyField(uid, component, nameof(InStealthComponent.LastVisibility));
        DirtyField(uid, component, nameof(InStealthComponent.LastUpdated));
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

        DirtyField(uid, component, nameof(InStealthComponent.LastVisibility));
        DirtyField(uid, component, nameof(InStealthComponent.LastUpdated));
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
        if (!Resolve(uid, ref component))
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
        var ev = new RefreshStealthEvent(uid);
        RaiseLocalEvent(uid, ref ev);

        if (ev.Entities.Count > 0 && GetBestStealthValues(ev.Entities) is { } best)
        {
            EnsureComp<InStealthComponent>(uid, out var comp);
            comp.MaxVisibility = best.MaxVisibility;
            comp.MinVisibility = best.MinVisibility;
            comp.ShimmerFrequency = best.ShimmerFrequency;

            comp.ChangeOnMovement = best.ChangeOnMovement;
            comp.MovementVisibilityRate = best.MovementVisibilityRate;
            comp.PassiveVisibilityRate = best.PassiveVisibilityRate;
            Dirty(uid, comp);
        }
        else
        {
            if (HasComp<InStealthComponent>(uid))
                RemCompDeferred<InStealthComponent>(uid);
        }
    }

    private StealthComponent? GetBestStealthValues(List<Entity<StealthComponent>> list)
    {
        if (list.Count == 0)
            return null;

        var bestValues = new StealthComponent();

        foreach (var ent in list)
        {
            var comp = ent.Comp;

            bestValues.ExamineThreshold = bestValues.ExamineThreshold < comp.ExamineThreshold ? bestValues.ExamineThreshold : comp.ExamineThreshold;
            bestValues.MinVisibility = bestValues.MinVisibility < comp.MinVisibility ? bestValues.MinVisibility : comp.MinVisibility;
            bestValues.MaxVisibility = bestValues.MaxVisibility < comp.MaxVisibility ? bestValues.MaxVisibility : comp.MaxVisibility;
            bestValues.ShimmerFrequency = bestValues.ShimmerFrequency < comp.ShimmerFrequency ? bestValues.ShimmerFrequency : comp.ShimmerFrequency;

            bestValues.PassiveVisibilityRate = bestValues.PassiveVisibilityRate < comp.PassiveVisibilityRate ? bestValues.PassiveVisibilityRate : comp.PassiveVisibilityRate;
            bestValues.MovementVisibilityRate = bestValues.MovementVisibilityRate < comp.MovementVisibilityRate ? bestValues.MovementVisibilityRate : comp.MovementVisibilityRate;
            bestValues.ChangeOnMovement |= comp.ChangeOnMovement;
        }

        return bestValues;
    }
}

[ByRefEvent]
public record struct RefreshStealthEvent(EntityUid Target) : IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;
    public List<Entity<StealthComponent>> Entities = new();
}
