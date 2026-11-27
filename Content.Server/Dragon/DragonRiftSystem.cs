using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.NPC;
using Content.Server.NPC.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.Dragon;
using Content.Shared.EntityTable;
using Content.Shared.Examine;
using Content.Shared.Pinpointer;
using Content.Shared.Sprite;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Dragon;

/// <summary>
/// Handles events for rift entities and rift updating.
/// </summary>
public sealed partial class DragonRiftSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DragonSystem _dragon = default!;
    [Dependency] private ISerializationManager _serManager = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnGetState(Entity<DragonRiftComponent> ent, ref ComponentGetState args)
    {
        args.State = new DragonRiftComponentState
        {
            State = ent.Comp.State,
        };
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<DragonRiftComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.State != DragonRiftState.Finished && comp.FinishTime >= _timing.CurTime)
            {
                // TODO: When we get autocall you can buff if the rift finishes / 3 rifts are up
                // for now they just keep 3 rifts up.

                if (comp.Dragon != null)
                    _dragon.RiftCharged(comp.Dragon.Value);

                RemComp<DamageableComponent>(uid);
                comp.State = DragonRiftState.Finished;
                Dirty(uid, comp);
            }

            if (comp.State < DragonRiftState.AlmostFinished && comp.FinishTime - TimeSpan.FromSeconds(comp.TimeToFinish / 2) > _timing.CurTime)
            {
                comp.State = DragonRiftState.AlmostFinished;
                Dirty(uid, comp);

                var msg = Loc.GetString("carp-rift-warning",
                    ("location", FormattedMessage.RemoveMarkupOrThrow(_navMap.GetNearestBeaconString((uid, xform)))));
                _chat.DispatchGlobalAnnouncement(msg, playSound: false, colorOverride: Color.Red);
                _audio.PlayGlobal(comp.AnnouncementSound, Filter.Broadcast(), true);
                _navMap.SetBeaconEnabled(uid, true);
            }

            if (_timing.CurTime > comp.NextSpawn)
            {
                comp.NextSpawn = _timing.CurTime + TimeSpan.FromSeconds(comp.SpawnCooldown);

                foreach (var spawn in _entityTable.GetSpawns(comp.Spawn))
                {
                    var ent = SpawnAtPosition(spawn, xform.Coordinates);

                    // Update their look to match the leader.
                    if (TryComp<RandomSpriteComponent>(comp.Dragon, out var randomSprite))
                    {
                        var spawnedSprite = EnsureComp<RandomSpriteComponent>(ent);
                        _serManager.CopyTo(randomSprite, ref spawnedSprite, notNullableOverride: true);
                        Dirty(ent, spawnedSprite);
                    }

                    if (comp.Dragon != null)
                        _npc.SetBlackboard(ent, NPCBlackboard.FollowTarget, new EntityCoordinates(comp.Dragon.Value, Vector2.Zero));
                }
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<DragonRiftComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("carp-rift-examine", ("percentage", Math.Round(1 - (ent.Comp.FinishTime - _timing.CurTime) / TimeSpan.FromSeconds(ent.Comp.TimeToFinish) * 100d))));
    }

    [SubscribeLocalEvent]
    private void OnAnchorChange(Entity<DragonRiftComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored && ent.Comp.State == DragonRiftState.Charging)
        {
            QueueDel(ent.Owner);
        }
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<DragonRiftComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Dragon != null)
            _dragon.RiftDestroyed(ent.Comp.Dragon.Value);
    }
}
