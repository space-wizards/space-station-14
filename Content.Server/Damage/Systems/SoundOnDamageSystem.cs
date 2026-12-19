using Content.Server.Damage.Components;
using Content.Server.Destructible;
using Content.Shared.Damage.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server.Damage.Systems;

/// <summary>
/// Plays <see cref="SoundOnDamageComponent.Sound"/> when an entity takes damage.
/// </summary>
public sealed partial class SoundOnDamageSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SoundOnDamageComponent, DamageChangedEvent>(
            OnDamageChanged,
            after: [typeof(DestructibleSystem)]);
    }

    private void OnDamageChanged(Entity<SoundOnDamageComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased)
            return;

        if (TerminatingOrDeleted(ent) || EntityManager.IsQueuedForDeletion(ent))
            return;

        if (_timing.CurTime < ent.Comp.NextSoundTime)
            return;

        ent.Comp.NextSoundTime = _timing.CurTime + ent.Comp.Cooldown;
        _audio.PlayPvs(ent.Comp.Sound, ent);
    }
}
