using Content.Shared.Mobs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Zombies.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Causes the zombie infection on this entity.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class CauseZombieInfectionEntityEffectsSystem : EntityEffectSystem<MobStateComponent, CauseZombieInfection>
{
    [Dependency] private SharedZombieSystem _zombie = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    // MobState because you have to die to become a zombie...
    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<CauseZombieInfection> args)
    {
        if (!_zombie.CanBeInfected(entity))
            return;

        _statusEffects.TrySetStatusEffectDuration(entity, _zombie.InfectedStatusEffect);
    }
}

/// <summary>
/// Cures the Zombie infection on this entity and optionally inoculates them against future infection.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class CureZombieInfectionEntityEffectsSystem : EntityEffectSystem<MobStateComponent, CureZombieInfection>
{
    [Dependency] private SharedZombieSystem _zombie = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    // MobState because you have to die to become a zombie...
    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<CureZombieInfection> args)
    {
        if (!_zombie.CanBeCured(entity))
            return;

        _statusEffects.TryRemoveStatusEffect(entity, _zombie.InfectedStatusEffect);

        if (args.Effect.Innoculate)
            _statusEffects.TrySetStatusEffectDuration(entity, _zombie.VaccinatedStatusEffect);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class CauseZombieInfection : EntityEffectBase<CauseZombieInfection>
{
    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("entity-effect-guidebook-cause-zombie-infection", ("chance", Probability));
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class CureZombieInfection : EntityEffectBase<CureZombieInfection>
{
    /// <summary>
    /// Do we also protect against future infections?
    /// </summary>
    [DataField]
    public bool Innoculate;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        if (Innoculate)
            return Loc.GetString("entity-effect-guidebook-innoculate-zombie-infection", ("chance", Probability));

        return Loc.GetString("entity-effect-guidebook-cure-zombie-infection", ("chance", Probability));
    }
}
