using Content.Shared.Anomaly.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Zombies.Components;
using Content.Shared.Zombies.Events;

namespace Content.Shared.Zombies.Systems;

/// <summary>
/// For handling status effects such as being infected or vaccinated.
/// </summary>
public abstract partial class SharedZombieSystem
{
    [SubscribeLocalEvent]
    private void OnInfectionAttempt(Entity<ZombifyOnDeathComponent> effect, ref StatusEffectRelayedEvent<RomerolInfectionAttemptEvent> args)
    {
        // Already infected.
        args.Args.CanBeInfected = false;
    }

    [SubscribeLocalEvent]
    private void OnInfectionAttempt(Entity<ZombieImmuneComponent> effect, ref StatusEffectRelayedEvent<RomerolInfectionAttemptEvent> args)
    {
        // Vaccines save lives!
        args.Args.CanBeInfected = false;
    }

    [SubscribeLocalEvent]
    private void OnInfectionAttempt(Entity<ZombieComponent> effect, ref RomerolInfectionAttemptEvent args)
    {
        // Already a zombie.
        args.CanBeInfected = false;
    }

    [SubscribeLocalEvent]
    private void OnCureAttempt(Entity<IncurableZombieComponent> effect, ref StatusEffectRelayedEvent<RomerolCureAttemptEvent> args)
    {
        // Cannot be cured.
        args.Args.CanBeCured = false;
    }

    [SubscribeLocalEvent]
    private void OnCureAttempt(Entity<ZombieComponent> effect, ref RomerolCureAttemptEvent args)
    {
        // Already a zombie.
        args.CanBeCured = false;
    }

    [SubscribeLocalEvent]
    private void OnImmunityCheck(Entity<ZombieImmuneComponent> effect, ref StatusEffectRelayedEvent<RomerolImmunityCheckEvent> args)
    {
        args.Args.IsImmune = true;
    }

    [SubscribeLocalEvent]
    private void OnImmunityCheck(Entity<ZombieComponent> effect, ref RomerolImmunityCheckEvent args)
    {
        // Already a zombie.
        args.IsImmune = true;
    }

    [SubscribeLocalEvent]
    private void OnZombification(Entity<ZombifyOnDeathComponent> effect, ref StatusEffectRelayedEvent<EntityZombifiedEvent> args)
    {
        // Delete infection status effects when zombified.
        QueueDel(effect);
    }

    [SubscribeLocalEvent]
    private void OnBeforeRemoveAnomalyOnDeath(Entity<ZombifyOnDeathComponent> infected, ref StatusEffectRelayedEvent<BeforeRemoveAnomalyOnDeathEvent> args)
    {
        // Pending zombies (e.g. infected non-zombies) do not remove their hosted anomaly on death.
        // Current zombies DO remove the anomaly on death.
        args.Args.Cancelled = true;
    }
}
