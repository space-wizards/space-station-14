using Content.Shared.Armor;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Zombies.Components;
using Content.Shared.Zombies.Events;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Shared.Zombies.Systems;

public abstract partial class SharedZombieSystem : EntitySystem
{
    // They are used elsewhere, for example in ZombieEntityEffectsSystem
    public readonly EntProtoId<StatusEffectComponent> InfectedStatusEffect = "StatusEffectRomerolInfection";
    public readonly EntProtoId<StatusEffectComponent> ZombifiedStatusEffect = "StatusEffectZombified";
    public readonly EntProtoId<StatusEffectComponent> VaccinatedStatusEffect = "StatusEffectRomerolVaccinated";

    [Dependency] protected EntityQuery<MobStateComponent> MobStateQuery;

    [SubscribeLocalEvent]
    private void OnResistanceQuery(Entity<ZombificationResistanceComponent> ent, ref InventoryRelayedEvent<ZombificationResistanceQueryEvent> query)
    {
        query.Args.TotalCoefficient *= ent.Comp.ZombificationResistanceCoefficient;
    }

    [SubscribeLocalEvent]
    private void OnArmorExamine(Entity<ZombificationResistanceComponent> ent, ref ArmorExamineEvent args)
    {
        var value = MathF.Round((1f - ent.Comp.ZombificationResistanceCoefficient) * 100, 1);

        if (value == 0)
            return;

        args.Msg.PushNewline();
        args.Msg.AddMarkupOrThrow(Loc.GetString(ent.Comp.Examine, ("value", value)));
    }

    [SubscribeLocalEvent]
    private void OnCombatModeShouldHandInteractUser(Entity<ZombieComponent> entity, ref CombatModeShouldHandInteractUserEvent args)
    {
        // Disallow empty-hand-interacting in combat mode.
        // Zombies can't interact anyways.
        // This also allows for attacking mobs which are items, e.g. mice
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnRefreshSpeed(EntityUid uid, ZombieComponent component, RefreshMovementSpeedModifiersEvent args)
    {
        var mod = component.ZombieMovementSpeedDebuff;
        args.ModifySpeed(mod, mod);
    }

    [SubscribeLocalEvent]
    private void OnRefreshNameModifiers(Entity<ZombieComponent> entity, ref RefreshNameModifiersEvent args)
    {
        args.AddModifier("zombie-name-prefix");
    }

    /// <summary>
    /// Checks whether an entity can be infected by romerol.
    /// </summary>
    /// <param name="target"> The entity to be checked. </param>
    /// <returns> Returns true when it can be infected, false if it's immune. </returns>
    [PublicAPI]
    public bool CanBeInfected(EntityUid target)
    {
        if (!MobStateQuery.HasComp(target))
            return false;

        var ev = new RomerolInfectionAttemptEvent();
        RaiseLocalEvent(target, ref ev);

        return ev.CanBeInfected;
    }

    /// <summary>
    /// Checks whether an entity can be cured of the romerol infection.
    /// </summary>
    /// <param name="target"> The entity to be checked. </param>
    /// <returns> Returns true when it can be cured, false if it's incurable. </returns>
    [PublicAPI]
    public bool CanBeCured(EntityUid target)
    {
        var ev = new RomerolCureAttemptEvent();
        RaiseLocalEvent(target, ref ev);

        return ev.CanBeCured;
    }

    /// <summary>
    /// Checks whether an entity is immune to the romerol infection.
    /// </summary>
    /// <param name="target"> The entity to be checked. </param>
    /// <returns> Returns true when it is immune, false if it isn't. </returns>
    [PublicAPI]
    public bool IsImmune(EntityUid target)
    {
        var ev = new RomerolImmunityCheckEvent();
        RaiseLocalEvent(target, ref ev);

        return ev.IsImmune;
    }
}
