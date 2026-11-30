using System.Linq;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stealth.Components;
using Robust.Shared.Containers;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    [SubscribeLocalEvent]
    private void OnStealthInit(Entity<StealthComponent> ent, ref MapInitEvent args)
    {
        RefreshTargetStealth(ent);
    }

    [SubscribeLocalEvent]
    private void OnStealthShutdown(Entity<StealthComponent> ent, ref ComponentShutdown args)
    {
        RefreshTargetStealth(ent);
    }

    [SubscribeLocalEvent]
    private void OnExamineAttempt(EntityUid uid, InStealthComponent component, ExamineAttemptEvent args)
    {
        if (GetVisibility(uid, component) > component.Data.ExamineThreshold)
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
        if (ent.Comp.Data.ExaminedDesc != null)
            args.PushMarkup(Loc.GetString(ent.Comp.Data.ExaminedDesc, ("target", ent)));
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

        RefreshTargetStealth((uid, component));
    }

    /// <summary>
    /// Forcefully refreshes stealth on the target entity or its parent.
    /// Meant for internal use.
    /// </summary>
    private void RefreshTargetStealth(Entity<StealthComponent> source, EntityUid? target = null)
    {
        if (target != null)
        {
            // If target is provided just refresh it for the target.
            RefreshStealth(target.Value);
        }
        else if (source.Comp.Innate)
        {
            // If target isn't provided and stealth is innate just refresh it for the source.
            RefreshStealth(source);
        }
        else if (_container.TryGetContainingContainer(source.Owner, out var container))
        {
            // If not innate, refresh the parent entity. 99% of the time it will be the entity holding the item/owning the status effect etc.
            // And if someone, somehow, somewhere makes an external entity grant stealth it will almost definitely need special handling anyway.
            RefreshStealth(container.Owner);
        }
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
        if (_timing.ApplyingState || !ent.Comp.Data.ChangeOnMovement)
            return;

        if (args.NewPosition.EntityId != args.OldPosition.EntityId)
            return;

        var delta = ent.Comp.Data.MovementVisibilityRate * (args.NewPosition.Position - args.OldPosition.Position).Length();
        ModifyVisibility(ent, delta);
    }

    [SubscribeLocalEvent]
    private void OnGetVisibilityModifiers(Entity<InStealthComponent> ent, ref GetVisibilityModifiersEvent args)
    {
        if (!ent.Comp.Data.ChangeOnMovement)
            return;

        var mod = args.SecondsSinceUpdate * ent.Comp.Data.PassiveVisibilityRate;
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

        component.LastVisibility = Math.Clamp(component.LastVisibility + delta, component.Data.MinVisibility, component.Data.MaxVisibility);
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

        component.LastVisibility = Math.Clamp(value, component.Data.MinVisibility, component.Data.MaxVisibility);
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

        return Math.Clamp(component.LastVisibility + ev.FlatModifier, component.Data.MinVisibility, component.Data.MaxVisibility);
    }

    /// <summary>
    /// Refreshes the stealth on an entity, fetching new values from status effects, inventory slots, etc.
    /// You need to call this when you expect an entity to gain or lose stealth.
    /// </summary>
    /// <param name="uid">The entity to refresh the stealth for.</param>
    public void RefreshStealth(EntityUid uid)
    {
        if (_timing.ApplyingState || TerminatingOrDeleted(uid))
            return;

        var ev = new RefreshStealthEvent(uid);
        RaiseLocalEvent(uid, ref ev);

        if (ev.Entities.Count > 0 && GetBestStealthValues(ev.Entities) is { } best)
        {
            EnsureComp<InStealthComponent>(uid, out var comp);

            var prevMovement = comp.Data.ChangeOnMovement;

            comp.Data.ExamineThreshold = best.ExamineThreshold;
            comp.Data.MaxVisibility = best.MaxVisibility;
            comp.Data.MinVisibility = best.MinVisibility;
            comp.Data.ShimmerFrequency = best.ShimmerFrequency;

            comp.Data.ChangeOnMovement = best.ChangeOnMovement;
            comp.Data.MovementVisibilityRate = best.MovementVisibilityRate;
            comp.Data.PassiveVisibilityRate = best.PassiveVisibilityRate;
            comp.Data.Visibility = best.Visibility; // Doesn't actually do anything but copying it over for safekeeping. This is actually handled by InStealthComponent.LastVisibility.

            // Only change visibility if we actually changed between movement-based and not-movement-based modes.
            if (prevMovement != comp.Data.ChangeOnMovement)
                SetVisibility(uid, best.Visibility ?? comp.Data.MaxVisibility, comp);

            DirtyField(uid, comp, nameof(InStealthComponent.Data));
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

        var bestValues = list.First().Comp.Data;

        foreach (var ent in list)
        {
            var comp = ent.Comp;

            if (comp.Prioritized) // Ignore everything. Just use the prioritized one instead.
                return comp.Data;

            if (comp.Data.ExamineThreshold < bestValues.ExamineThreshold)
            {
                bestValues.ExamineThreshold = comp.Data.ExamineThreshold;
                bestValues.ExaminedDesc = comp.Data.ExaminedDesc;
            }

            bestValues.ExamineThreshold = Math.Min(bestValues.ExamineThreshold, comp.Data.ExamineThreshold);
            bestValues.MinVisibility = Math.Min(bestValues.MinVisibility, comp.Data.MinVisibility);
            bestValues.MaxVisibility = Math.Min(bestValues.MaxVisibility, comp.Data.MaxVisibility);
            bestValues.ShimmerFrequency = Math.Min(bestValues.ShimmerFrequency, comp.Data.ShimmerFrequency);

            bestValues.PassiveVisibilityRate = Math.Min(bestValues.PassiveVisibilityRate, comp.Data.PassiveVisibilityRate);
            bestValues.MovementVisibilityRate = Math.Min(bestValues.MovementVisibilityRate, comp.Data.MovementVisibilityRate);

            // Setting these two separately makes no sense.
            // So we only care for copying them if you have a set visibility that doesn't change on movement.
            if (comp.Data.Visibility != null && !comp.Data.ChangeOnMovement)
            {
                // If we already have a value, pick between said value and the new one.
                // If we don't, just pick between the incoming value twice.
                bestValues.Visibility = Math.Min(bestValues.Visibility ?? comp.Data.Visibility.Value, comp.Data.Visibility.Value);
                bestValues.ChangeOnMovement = comp.Data.ChangeOnMovement;
            }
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
/// Used to neatly store and pass around stealth data.
/// </summary>
[DataDefinition]
[Serializable, NetSerializable]
public partial record struct StealthData
{
    /// <summary>
    /// Minimum visibility before the entity becomes unexaminable (and thus no longer appears on context menus).
    /// </summary>
    [DataField]
    public float ExamineThreshold = 0.5f;

    /// <summary>
    /// Localization string for how you'd like to describe this effect.
    /// </summary>
    [DataField]
    public LocId? ExaminedDesc = "stealth-visual-effect";

    /// <summary>
    /// Minimum visibility. Note that the visual effect caps out at -1, but this value is allowed to be larger or smaller.
    /// </summary>
    [DataField]
    public float MinVisibility = -1f;

    /// <summary>
    /// Maximum visibility. Note that the visual effect caps out at +1, but this value is allowed to be larger or smaller.
    /// </summary>
    [DataField]
    public float MaxVisibility = 1.5f;

    /// <summary>
    /// The frequency of the shimmer effect. 0 disables the shimmering, leaving only a static distortion.
    /// </summary>
    [DataField]
    public float ShimmerFrequency = 1f;

    /// <summary>
    /// Forced visibility to be granted by this component.
    /// Applies to the entity if <see cref="ChangeOnMovement"/> is false.
    /// </summary>
    [DataField]
    public float? Visibility;

    /// <summary>
    /// Whether the visibility of the target entity should change based on movement.
    /// </summary>
    [DataField]
    public bool ChangeOnMovement = true;

    /// <summary>
    /// Rate that effects how fast an entity's visibility passively changes.
    /// </summary>
    [DataField]
    public float PassiveVisibilityRate = -0.15f;

    /// <summary>
    /// Rate for movement induced visibility changes. Scales with distance moved.
    /// </summary>
    [DataField]
    public float MovementVisibilityRate = 0.2f;

    public StealthData()
    {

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
