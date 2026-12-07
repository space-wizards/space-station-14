using Content.Shared.Administration.Logs;
using Content.Shared.Atmos.Components;
using Content.Shared.Database;
using Content.Shared.IgnitionSource;
using Content.Shared.Toggleable;
using JetBrains.Annotations;

namespace Content.Shared.Atmos.EntitySystems;

public abstract partial class FlammableSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] protected SharedIgnitionSourceSystem IgnitionSourceSystem = default!;

    /// <summary>
    /// Adjusts the firestacks of an entity by a value.
    /// </summary>
    [PublicAPI]
    public void AdjustFireStacks(EntityUid uid, float relativeFireStacks, FlammableComponent? flammable = null, bool ignite = false)
    {
        if (!Resolve(uid, ref flammable))
            return;

        SetFireStacks(uid, flammable.FireStacks + relativeFireStacks, flammable, ignite);
    }

    /// <summary>
    /// Directly sets the firestacks of an entity to some value.
    /// </summary>
    [PublicAPI]
    public void SetFireStacks(EntityUid uid, float stacks, FlammableComponent? flammable = null, bool ignite = false)
    {
        if (!Resolve(uid, ref flammable))
            return;

        flammable.FireStacks = MathF.Min(MathF.Max(flammable.MinimumFireStacks, stacks), flammable.MaximumFireStacks);
        DirtyField(uid, flammable, nameof(FlammableComponent.FireStacks));

        if (flammable.FireStacks <= 0)
        {
            TryExtinguish((uid, flammable));
        }
        else
        {
            flammable.OnFire |= ignite;
            DirtyField(uid, flammable, nameof(FlammableComponent.OnFire));

            UpdateAppearance(uid, flammable);
        }
    }

    /// <summary>
    /// Extinguishes an entity if it can be extinguished.
    /// </summary>
    /// <returns>
    /// Whether <paramref name="ent"/> was extinguished.
    /// </returns>
    [PublicAPI]
    public bool TryExtinguish(Entity<FlammableComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        if (!ent.Comp.OnFire || !ent.Comp.CanExtinguish)
            return false;

        _adminLogger.Add(LogType.Flammable, $"{ToPrettyString(ent):entity} stopped being on fire damage");

        ent.Comp.OnFire = false;
        DirtyField(ent, ent.Comp, nameof(FlammableComponent.OnFire));

        ent.Comp.FireStacks = 0;
        DirtyField(ent, ent.Comp, nameof(FlammableComponent.FireStacks));

        IgnitionSourceSystem.SetIgnited(ent.Owner, false);

        var extinguished = new ExtinguishedEvent();
        RaiseLocalEvent(ent, ref extinguished);

        UpdateAppearance(ent, ent.Comp);
        return true;
    }

    /// <summary>
    /// Ignites the entity.
    /// </summary>
    [PublicAPI]
    public void Ignite(EntityUid uid, EntityUid ignitionSource, FlammableComponent? flammable = null,
        EntityUid? ignitionSourceUser = null)
    {
        if (!Resolve(uid, ref flammable))
            return;

        if (flammable.AlwaysCombustible)
        {
            flammable.FireStacks = Math.Max(flammable.FirestacksOnIgnite, flammable.FireStacks);
            DirtyField(uid, flammable, nameof(FlammableComponent.OnFire));
        }

        if (flammable.FireStacks > 0 && !flammable.OnFire)
        {
            if (ignitionSourceUser != null)
                _adminLogger.Add(LogType.Flammable, $"{ToPrettyString(uid):target} set on fire by {ToPrettyString(ignitionSourceUser.Value):actor} with {ToPrettyString(ignitionSource):tool}");
            else
                _adminLogger.Add(LogType.Flammable, $"{ToPrettyString(uid):target} set on fire by {ToPrettyString(ignitionSource):actor}");
            flammable.OnFire = true;
            DirtyField(uid, flammable, nameof(FlammableComponent.FireStacks));

            var extinguished = new IgnitedEvent();
            RaiseLocalEvent(uid, ref extinguished);
        }

        UpdateAppearance(uid, flammable);
    }

    /// <summary>
    /// Updates the appearance of an entity with <see cref="FlammableComponent"/> to reflect it's current state.
    /// </summary>
    public void UpdateAppearance(EntityUid uid, FlammableComponent? flammable = null, AppearanceComponent? appearance = null)
    {
        if (!Resolve(uid, ref flammable, ref appearance))
            return;

        _appearance.SetData(uid, FireVisuals.OnFire, flammable.OnFire, appearance);
        _appearance.SetData(uid, FireVisuals.FireStacks, flammable.FireStacks, appearance);

        if (flammable.Displacement != null)
            _appearance.SetData(uid, FireVisuals.FireDisplacement, flammable.Displacement.Value.Id, appearance);
        else
            _appearance.RemoveData(uid, FireVisuals.FireDisplacement);

        // Also enable toggleable-light visuals
        // This is intended so that matches & candles can re-use code for un-shaded layers on in-hand sprites.
        // However, this could cause conflicts if something is ACTUALLY both a toggleable light and flammable.
        // if that ever happens, then fire visuals will need to implement their own in-hand sprite management.
        _appearance.SetData(uid, ToggleableVisuals.Enabled, flammable.OnFire, appearance);
    }

    public void CopyComponent(Entity<FlammableComponent?> entity, EntityUid clone)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return;

        // Don't clone being on fire here.
        var cloneComp = EnsureComp<FlammableComponent>(clone);
        cloneComp.Displacement = entity.Comp.Displacement;
        cloneComp.AlwaysCombustible = entity.Comp.AlwaysCombustible;
        cloneComp.CanExtinguish = entity.Comp.CanExtinguish;
        cloneComp.Damage = entity.Comp.Damage.Clone();
        cloneComp.FirestackFade = entity.Comp.FirestackFade;
        cloneComp.FirestacksOnIgnite = entity.Comp.FirestacksOnIgnite;
        cloneComp.MaximumFireStacks = entity.Comp.MaximumFireStacks;
        cloneComp.MinimumFireStacks = entity.Comp.MinimumFireStacks;
        cloneComp.ResistTime = entity.Comp.ResistTime;
        Dirty(clone, cloneComp);

        UpdateAppearance(clone, cloneComp);
    }
}
