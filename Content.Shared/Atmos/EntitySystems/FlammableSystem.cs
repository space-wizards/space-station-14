using Content.Shared.Administration.Logs;
using Content.Shared.Atmos.Components;
using Content.Shared.Database;
using Content.Shared.IgnitionSource;
using Content.Shared.Toggleable;
using JetBrains.Annotations;

namespace Content.Shared.Atmos.EntitySystems;

public abstract partial class FlammableSystem : EntitySystem
{
    [Dependency] public SharedAppearanceSystem Appearance = default!;
    [Dependency] public SharedIgnitionSourceSystem IgnitionSourceSystem = default!;
    [Dependency] public ISharedAdminLogManager AdminLogger = default!;

    public void AdjustFireStacks(EntityUid uid, float relativeFireStacks, FlammableComponent? flammable = null, bool ignite = false)
    {
        if (!Resolve(uid, ref flammable))
            return;

        SetFireStacks(uid, flammable.FireStacks + relativeFireStacks, flammable, ignite);
    }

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
            UpdateAppearance(uid, flammable);
            DirtyField(uid, flammable, nameof(FlammableComponent.OnFire));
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

        AdminLogger.Add(LogType.Flammable, $"{ToPrettyString(ent):entity} stopped being on fire damage");
        ent.Comp.OnFire = false;
        ent.Comp.FireStacks = 0;
        DirtyField(ent, ent.Comp, nameof(FlammableComponent.FireStacks));
        DirtyField(ent, ent.Comp, nameof(FlammableComponent.OnFire));

        IgnitionSourceSystem.SetIgnited(ent.Owner, false);

        var extinguished = new ExtinguishedEvent();
        RaiseLocalEvent(ent, ref extinguished);

        UpdateAppearance(ent, ent.Comp);
        return true;
    }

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
                AdminLogger.Add(LogType.Flammable, $"{ToPrettyString(uid):target} set on fire by {ToPrettyString(ignitionSourceUser.Value):actor} with {ToPrettyString(ignitionSource):tool}");
            else
                AdminLogger.Add(LogType.Flammable, $"{ToPrettyString(uid):target} set on fire by {ToPrettyString(ignitionSource):actor}");
            flammable.OnFire = true;
            DirtyField(uid, flammable, nameof(FlammableComponent.FireStacks));

            var extinguished = new IgnitedEvent();
            RaiseLocalEvent(uid, ref extinguished);
        }

        UpdateAppearance(uid, flammable);
    }

    public void UpdateAppearance(EntityUid uid, FlammableComponent? flammable = null, AppearanceComponent? appearance = null)
    {
        if (!Resolve(uid, ref flammable, ref appearance))
            return;

        Appearance.SetData(uid, FireVisuals.OnFire, flammable.OnFire, appearance);
        Appearance.SetData(uid, FireVisuals.FireStacks, flammable.FireStacks, appearance);

        if (flammable.Displacement != null)
            Appearance.SetData(uid, FireVisuals.FireDisplacement, flammable.Displacement.Value.Id, appearance);
        else
            Appearance.RemoveData(uid, FireVisuals.FireDisplacement);

        // Also enable toggleable-light visuals
        // This is intended so that matches & candles can re-use code for un-shaded layers on in-hand sprites.
        // However, this could cause conflicts if something is ACTUALLY both a toggleable light and flammable.
        // if that ever happens, then fire visuals will need to implement their own in-hand sprite management.
        Appearance.SetData(uid, ToggleableVisuals.Enabled, flammable.OnFire, appearance);
    }
}
