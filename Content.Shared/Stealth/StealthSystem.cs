using System.Linq;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stealth.Components;
using Robust.Shared.Timing;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    [SubscribeLocalEvent]
    private void OnStealthInit(Entity<StealthComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Innate)
            RefreshStealth(ent);
    }

    [SubscribeLocalEvent]
    private void OnStealthShutdown(Entity<StealthComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Innate)
            RefreshStealth(ent);
    }

    [SubscribeLocalEvent]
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

    [SubscribeLocalEvent]
    private void OnExamined(Entity<InStealthComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.ExaminedDesc != null)
            args.PushMarkup(Loc.GetString(ent.Comp.ExaminedDesc, ("target", ent)));
    }

    /// <summary>
    /// Enables or disables the <see cref="StealthComponent"/> on an entity.
    /// If the stealth is innate, it is also refreshed.
    /// </summary>
    /// <param name="uid">The entity to toggle the component on.</param>
    /// <param name="value">Whether to toggle on or off.</param>
    /// <param name="component">The component, which gets resolved.</param>
    public virtual void SetEnabled(EntityUid uid, bool value, StealthComponent? component = null)
    {
        if (!Resolve(uid, ref component, false) || component.Enabled == value)
            return;

        component.Enabled = value;
        Dirty(uid, component);

        if (component.Innate)
            RefreshStealth(uid);
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(EntityUid uid, InStealthComponent component, MobStateChangedEvent args)
    {
        RefreshStealth(uid);
    }

    [SubscribeLocalEvent]
    private void OnPaused(Entity<InStealthComponent> ent, ref EntityPausedEvent args)
    {
        ent.Comp.LastVisibility = GetVisibility(ent, ent.Comp);
        ent.Comp.LastUpdated = null;
        DirtyField(ent, ent.Comp, nameof(InStealthComponent.LastVisibility));
        DirtyField(ent, ent.Comp, nameof(InStealthComponent.LastUpdated));
    }

    [SubscribeLocalEvent]
    private void OnUnpaused(Entity<InStealthComponent> ent, ref EntityUnpausedEvent args)
    {
        ent.Comp.LastUpdated = _timing.CurTime;
        DirtyField(ent, ent.Comp, nameof(InStealthComponent.LastUpdated));
    }

    [SubscribeLocalEvent]
    protected virtual void OnInit(Entity<InStealthComponent> ent, ref ComponentInit args)
    {
        if (ent.Comp.LastUpdated != null || Paused(ent))
            return;

        ent.Comp.LastUpdated = _timing.CurTime;
        DirtyField(ent, ent.Comp, nameof(InStealthComponent.LastUpdated));
    }

    [SubscribeLocalEvent]
    private void OnMove(Entity<InStealthComponent> ent, ref MoveEvent args)
    {
        if (_timing.ApplyingState || !ent.Comp.ChangeOnMovement)
            return;

        if (args.NewPosition.EntityId != args.OldPosition.EntityId)
            return;

        var delta = ent.Comp.MovementVisibilityRate * (args.NewPosition.Position - args.OldPosition.Position).Length();
        ModifyVisibility(ent, delta);
    }

    [SubscribeLocalEvent]
    private void OnGetVisibilityModifiers(Entity<InStealthComponent> ent, ref GetVisibilityModifiersEvent args)
    {
        if (!ent.Comp.ChangeOnMovement)
            return;

        var mod = args.SecondsSinceUpdate * ent.Comp.PassiveVisibilityRate;
        args.FlatModifier += mod;
    }

    /// <summary>
    /// Modifies the visibility for a stealthed entity based on the delta provided.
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
    /// Sets the visibility for a stealthed entity directly with no modifications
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
    /// Gets the current visibility from the <see cref="InStealthComponent"/>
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
    /// Refreshes the stealth on an entity, fetching new values from status effects, inventory slots, etc.
    /// You need to call this when you expect an entity to gain or lose stealth.
    /// </summary>
    /// <param name="uid">The entity to refresh the stealth for.</param>
    public void RefreshStealth(EntityUid uid)
    {
        if (_timing.ApplyingState)
            return;

        var ev = new RefreshStealthEvent(uid);
        RaiseLocalEvent(uid, ref ev);

        if (ev.Entities.Count > 0 && GetBestStealthValues(ev.Entities) is { } best)
        {
            EnsureComp<InStealthComponent>(uid, out var comp);
            comp.ExamineThreshold = best.ExamineThreshold;
            comp.MaxVisibility = best.MaxVisibility;
            comp.MinVisibility = best.MinVisibility;
            comp.ShimmerFrequency = best.ShimmerFrequency;

            comp.ChangeOnMovement = best.ChangeOnMovement;
            comp.MovementVisibilityRate = best.MovementVisibilityRate;
            comp.PassiveVisibilityRate = best.PassiveVisibilityRate;

            // Our stealth is not affected by movement, and we force visibility onto the entity, so we set it.
            // Setting visibility when we are affected by movement on every refresh is kinda ass because itll just flash us as visible briefly.
            // So we only set it if our stealth is not affected by movement.
            if (!comp.ChangeOnMovement && best.Visibility != null)
                SetVisibility(uid, best.Visibility.Value, comp);

            Dirty(uid, comp);
        }
        else
        {
            if (HasComp<InStealthComponent>(uid))
                RemCompDeferred<InStealthComponent>(uid);
        }
    }

    /// <summary>
    /// Returns the best values for stealth based on a list of entities with <see cref="StealthComponent"/>
    /// </summary>
    /// <param name="list">The list of entities.</param>
    /// <returns>A new component, containing the best attributes from the entities in the list.</returns>
    private StealthData? GetBestStealthValues(List<Entity<StealthComponent>> list)
    {
        if (list.Count == 0)
            return null;

        var bestValues = new StealthData(list.First().Comp);

        foreach (var ent in list)
        {
            var comp = ent.Comp;

            if (comp.Prioritized) // Ignore everything. Just use the prioritized one instead.
                return new StealthData(comp);

            if (comp.ExamineThreshold < bestValues.ExamineThreshold)
            {
                bestValues.ExamineThreshold = comp.ExamineThreshold;
                bestValues.ExaminedDesc = comp.ExaminedDesc;
            }

            bestValues.ExamineThreshold = Math.Min(bestValues.ExamineThreshold, comp.ExamineThreshold);
            bestValues.MinVisibility = Math.Min(bestValues.MinVisibility, comp.MinVisibility);
            bestValues.MaxVisibility = Math.Min(bestValues.MaxVisibility, comp.MaxVisibility);
            bestValues.ShimmerFrequency = Math.Min(bestValues.ShimmerFrequency, comp.ShimmerFrequency);
            bestValues.Visibility = bestValues.Visibility < comp.Visibility ? bestValues.Visibility : comp.Visibility; // Cannot check Math.Min here since these are nullable and might end up being null afterward too.

            bestValues.PassiveVisibilityRate = Math.Min(bestValues.PassiveVisibilityRate, comp.PassiveVisibilityRate);
            bestValues.MovementVisibilityRate = Math.Min(bestValues.MovementVisibilityRate, comp.MovementVisibilityRate);

            // The "worst" option is not changing on movement, and we search for the best option
            // So we assume the worst and hope for the best :)
            // I mean... It is not the "worst" for the player, but certainly the "worst" to code around if we assume it was "best"
            bestValues.ChangeOnMovement |= comp.ChangeOnMovement;
        }

        return bestValues;
    }
}

/// <summary>
///     Used to run through any stealth effecting components on the entity.
/// </summary>
public sealed class GetVisibilityModifiersEvent : EntityEventArgs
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

/// <summary>
/// Just used to neatly pass around stealth data.
/// </summary>
[DataDefinition]
public sealed partial class StealthData // Not used in the actual component because itd cause a huge breaking change and dirtying all of this data would be very expensive on every refresh.
{
    public float ExamineThreshold;
    public LocId? ExaminedDesc;
    public float MinVisibility;
    public float MaxVisibility;
    public float ShimmerFrequency;
    public float? Visibility;
    public float PassiveVisibilityRate;
    public float MovementVisibilityRate;
    public bool ChangeOnMovement;

    public StealthData(StealthComponent comp)
    {
        CopyFromStealth(comp);
    }

    public void CopyFromStealth(StealthComponent comp)
    {
        ExamineThreshold = comp.ExamineThreshold;
        ExaminedDesc = comp.ExaminedDesc;
        MinVisibility = comp.MinVisibility;
        MaxVisibility = comp.MaxVisibility;
        ShimmerFrequency = comp.ShimmerFrequency;
        Visibility = comp.Visibility;
        PassiveVisibilityRate = comp.PassiveVisibilityRate;
        MovementVisibilityRate = comp.MovementVisibilityRate;
        ChangeOnMovement = comp.ChangeOnMovement;
    }
}

/// <summary>
/// Used to gather the strongest stealth attributes from other entities, such as inventory items or status effects.
/// </summary>
/// <param name="Target">The entity we are refreshing stealth for.</param>
[ByRefEvent]
public record struct RefreshStealthEvent(EntityUid Target) : IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;
    public List<Entity<StealthComponent>> Entities = new();
}
