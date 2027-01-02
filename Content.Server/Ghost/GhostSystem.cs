using System.Linq;
using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Roles.Jobs;
using Content.Shared.Actions;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Eye;
using Content.Shared.FixedPoint;
using Content.Shared.Follower;
using Content.Shared.Follower.Components;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Ghost.Systems;
using Content.Shared.GhostTypes;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Tag;
using Content.Shared.Warps;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Ghost
{
    /// <summary>
    /// A system for handling interactions with ghosts ("observers").
    /// These are noncorporeal player entities (generally after dying in-round) that can roam and warp around.
    /// </summary>
    public sealed partial class GhostSystem : SharedGhostSystem
    {
        [Dependency] private SharedActionsSystem _actions = default!;
        [Dependency] private IAdminLogManager _adminLog = default!;
        [Dependency] private SharedEyeSystem _eye = default!;
        [Dependency] private FollowerSystem _followerSystem = default!;
        [Dependency] private JobSystem _jobs = default!;
        [Dependency] private EntityLookupSystem _lookup = default!;
        [Dependency] private MindSystem _minds = default!;
        [Dependency] private MobStateSystem _mobState = default!;
        [Dependency] private SharedPhysicsSystem _physics = default!;
        [Dependency] private ISharedPlayerManager _player = default!;
        [Dependency] private TransformSystem _transformSystem = default!;
        [Dependency] private VisibilitySystem _visibilitySystem = default!;
        [Dependency] private MetaDataSystem _metaData = default!;
        [Dependency] private MobThresholdSystem _mobThresholdSystem = default!;
        [Dependency] private IConfigurationManager _configurationManager = default!;
        [Dependency] private IChatManager _chatManager = default!;
        [Dependency] private SharedMindSystem _mind = default!;
        [Dependency] private ServerGameTicker _gameTicker = default!;
        [Dependency] private DamageableSystem _damageable = default!;
        [Dependency] private SharedPopupSystem _popup = default!;
        [Dependency] private IRobustRandom _random = default!;
        [Dependency] private TagSystem _tag = default!;
        [Dependency] private NameModifierSystem _nameMod = default!;
        [Dependency] private GhostSpriteStateSystem _ghostState = default!;

        private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);
        private TimeSpan _lastUpdateTime = TimeSpan.Zero;

        private bool _hasFollowedPlayers;

        [Dependency] private EntityQuery<GhostComponent> _ghostQuery = default!;
        [Dependency] private EntityQuery<FollowerComponent> _followerQuery = default!;
        [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;

        private static readonly ProtoId<TagPrototype> AllowGhostShownByEventTag = "AllowGhostShownByEvent";
        private static readonly ProtoId<DamageTypePrototype> AsphyxiationDamageType = "Asphyxiation";

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<GhostComponent, ComponentStartup>(OnGhostStartup);
            SubscribeLocalEvent<GhostComponent, MapInitEvent>(OnMapInit);
            SubscribeLocalEvent<GhostComponent, ComponentShutdown>(OnGhostShutdown);

            SubscribeLocalEvent<GhostComponent, MindRemovedMessage>(OnMindRemovedMessage);
            SubscribeLocalEvent<GhostComponent, MindUnvisitedMessage>(OnMindUnvisitedMessage);
            SubscribeLocalEvent<GhostComponent, PlayerDetachedEvent>(OnPlayerDetached);

            SubscribeLocalEvent<GhostOnMoveComponent, MoveInputEvent>(OnRelayMoveInput);

            SubscribeNetworkEvent<GhostWarpsRequestEvent>(OnGhostWarpsRequest);
            SubscribeNetworkEvent<GhostReturnToBodyRequest>(OnGhostReturnToBodyRequest);
            SubscribeNetworkEvent<GhostWarpToTargetRequestEvent>(OnGhostWarpToTargetRequest);
            SubscribeNetworkEvent<GhostnadoRequestEvent>(OnGhostnadoRequest);
            SubscribeNetworkEvent<WarpToRandomFollowedRequestEvent>(OnWarpToRandomFollowedRequest);
            SubscribeNetworkEvent<WarpToRandomRequestEvent>(OnWarpToRandomRequest);

            SubscribeLocalEvent<GhostComponent, ToggleGhostHearingActionEvent>(OnGhostHearingAction);
            SubscribeLocalEvent<GhostComponent, InsertIntoEntityStorageAttemptEvent>(OnEntityStorageInsertAttempt);

            SubscribeLocalEvent<RoundEndMessageEvent>(_ => MakeVisible(true));
            SubscribeLocalEvent<ToggleGhostVisibilityToAllEvent>(OnToggleGhostVisibilityToAll);

            SubscribeLocalEvent<GhostComponent, GetVisMaskEvent>(OnGhostVis);
            SubscribeLocalEvent<GhostComponent, ClickEntityLinkEvent>(OnGhostClickEntityLink);
        }

        public override void Update(float frameTime)
        {
            base.Update(frameTime);

            if (_lastUpdateTime + UpdateInterval > GameTiming.CurTime)
                return;

            _lastUpdateTime = GameTiming.CurTime;

            var hasFollowedPlayers = _followerSystem.GetMostGhostFollowed() is not null;
            if (hasFollowedPlayers == _hasFollowedPlayers)
                return;

            _hasFollowedPlayers = hasFollowedPlayers;

            foreach (var session in _player.Sessions)
            {
                if (session.AttachedEntity is not { Valid: true } uid || !_ghostQuery.HasComp(uid))
                    continue;

                RaiseNetworkEvent(new GhostnadoResponseEvent(hasFollowedPlayers), session);
            }
        }

        private void OnGhostVis(Entity<GhostComponent> ent, ref GetVisMaskEvent args)
        {
            // If component not deleting they can see ghosts.
            if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            {
                args.VisibilityMask |= (int)VisibilityFlags.Ghost;
            }
        }

        private void OnGhostHearingAction(EntityUid uid, GhostComponent component, ToggleGhostHearingActionEvent args)
        {
            args.Handled = true;

            if (HasComp<GhostHearingComponent>(uid))
            {
                RemComp<GhostHearingComponent>(uid);
                _actions.SetToggled(component.ToggleGhostHearingActionEntity, true);
            }
            else
            {
                AddComp<GhostHearingComponent>(uid);
                _actions.SetToggled(component.ToggleGhostHearingActionEntity, false);
            }

            var str = HasComp<GhostHearingComponent>(uid)
                ? Loc.GetString("ghost-gui-toggle-hearing-popup-on")
                : Loc.GetString("ghost-gui-toggle-hearing-popup-off");

            Popup.PopupEntity(str, uid, uid);
            Dirty(uid, component);
        }

        private void OnRelayMoveInput(EntityUid uid, GhostOnMoveComponent component, ref MoveInputEvent args)
        {
            // If they haven't actually moved then ignore it.
            if ((args.Entity.Comp.HeldMoveButtons &
                 (MoveButtons.Down | MoveButtons.Left | MoveButtons.Up | MoveButtons.Right)) == 0x0)
            {
                return;
            }

            // Let's not ghost if our mind is visiting...
            if (HasComp<VisitingMindComponent>(uid))
                return;

            if (!_minds.TryGetMind(uid, out var mindId, out var mind) || mind.IsVisitingEntity)
                return;

            if (component.MustBeDead && (_mobState.IsAlive(uid) || _mobState.IsCritical(uid)))
                return;

            OnGhostAttempt(mindId, component.CanReturn, mind: mind);
        }

        private void OnGhostStartup(EntityUid uid, GhostComponent component, ComponentStartup args)
        {
            // Allow this entity to be seen by other ghosts.
            var visibility = EnsureComp<VisibilityComponent>(uid);

            if (_gameTicker.RunLevel != GameRunLevel.PostRound)
            {
                _visibilitySystem.AddLayer((uid, visibility), (int) VisibilityFlags.Ghost, false);
                _visibilitySystem.RemoveLayer((uid, visibility), (int) VisibilityFlags.Normal, false);
                _visibilitySystem.RefreshVisibility(uid, visibilityComponent: visibility);
            }

            _eye.RefreshVisibilityMask(uid);
            var time = GameTiming.RealTime;
            component.TimeOfDeath = time;

            Dirty(uid, component);
        }

        private void OnGhostShutdown(EntityUid uid, GhostComponent component, ref ComponentShutdown args)
        {
            // Perf: If the entity is deleting itself, no reason to change these back.
            if (Terminating(uid))
                return;

            // Entity can't be seen by ghosts anymore.
            if (TryComp(uid, out VisibilityComponent? visibility))
            {
                _visibilitySystem.RemoveLayer((uid, visibility), (int) VisibilityFlags.Ghost, false);
                _visibilitySystem.AddLayer((uid, visibility), (int) VisibilityFlags.Normal, false);
                _visibilitySystem.RefreshVisibility(uid, visibilityComponent: visibility);
            }

            // Entity can't see ghosts anymore.
            _eye.RefreshVisibilityMask(uid);
            _actions.RemoveAction(uid, component.BooActionEntity);
        }

        private void OnMapInit(EntityUid uid, GhostComponent component, MapInitEvent args)
        {
            _actions.AddAction(uid, ref component.BooActionEntity, component.BooAction);
            _actions.AddAction(uid, ref component.ToggleGhostHearingActionEntity, component.ToggleGhostHearingAction);
            _actions.AddAction(uid, ref component.ToggleLightingActionEntity, component.ToggleLightingAction);
            _actions.AddAction(uid, ref component.ToggleFoVActionEntity, component.ToggleFoVAction);
            _actions.AddAction(uid, ref component.ToggleGhostsActionEntity, component.ToggleGhostsAction);
        }

        #region Ghost Deletion

        private void OnMindRemovedMessage(EntityUid uid, GhostComponent component, MindRemovedMessage args)
        {
            DeleteEntity(uid);
        }

        private void OnMindUnvisitedMessage(EntityUid uid, GhostComponent component, MindUnvisitedMessage args)
        {
            DeleteEntity(uid);
        }

        private void OnPlayerDetached(EntityUid uid, GhostComponent component, PlayerDetachedEvent args)
        {
            DeleteEntity(uid);
        }

        private void DeleteEntity(EntityUid uid)
        {
            if (Deleted(uid) || Terminating(uid))
                return;

            QueueDel(uid);
        }

        #endregion

        private void OnGhostReturnToBodyRequest(GhostReturnToBodyRequest msg, EntitySessionEventArgs args)
        {
            if (args.SenderSession.AttachedEntity is not {Valid: true} attached
                || !_ghostQuery.TryComp(attached, out var ghost)
                || !ghost.CanReturnToBody
                || !TryComp(attached, out ActorComponent? actor))
            {
                Log.Warning($"User {args.SenderSession.Name} sent an invalid {nameof(GhostReturnToBodyRequest)}");
                return;
            }

            _mind.UnVisit(actor.PlayerSession);
        }

        #region Warp

        public bool CanGhostWarp(ICommonSession session, out EntityUid entity)
        {
            if (session.AttachedEntity is not { Valid: true } sessionEntity
                || !_ghostQuery.HasComp(sessionEntity))
            {
                entity = default;
                return false;
            }

            entity = sessionEntity;
            return true;
        }

        // Warping is done here and not on the client as the client may never have been sent the target.
        private void OnGhostClickEntityLink(Entity<GhostComponent> ent, ref ClickEntityLinkEvent args)
        {
            if (args.Handled || !CheckCanChatWarp(ent, args.Target))
                return;

            args.Handled = true;

            if (!args.Pure)
                _followerSystem.StartFollowingEntity(ent, args.Target);
        }

        private void OnGhostWarpsRequest(GhostWarpsRequestEvent msg, EntitySessionEventArgs args)
        {
            if (!CanGhostWarp(args.SenderSession, out var player))
            {
                Log.Warning($"User {args.SenderSession.Name} sent a {nameof(GhostWarpsRequestEvent)} without being a ghost.");
                return;
            }

            var response = new GhostWarpsResponseEvent(GetPlayerWarps(player).Concat(GetLocationWarps()).ToList());
            RaiseNetworkEvent(response, args.SenderSession.Channel);
        }

        private void OnGhostWarpToTargetRequest(GhostWarpToTargetRequestEvent msg, EntitySessionEventArgs args)
        {
            if (!CanGhostWarp(args.SenderSession, out var player))
            {
                Log.Warning($"User {args.SenderSession.Name} tried to warp to {msg.Target} without being a ghost.");
                return;
            }

            var target = GetEntity(msg.Target);

            if (!Exists(target))
            {
                Log.Warning($"User {args.SenderSession.Name} tried to warp to an invalid entity id: {msg.Target}");
                return;
            }

            WarpTo(player, target);
        }

        /// <summary>
        /// Request to warp to the player with the most ghost followers.
        /// </summary>
        private void OnGhostnadoRequest(GhostnadoRequestEvent msg, EntitySessionEventArgs args)
        {
            if (!CanGhostWarp(args.SenderSession, out var player))
            {
                Log.Warning($"User {args.SenderSession.Name} tried to ghostnado without being a ghost.");
                return;
            }

            SendGhostnadoResponse(player, args.SenderSession, msg.Warp);
        }

        /// <summary>
        /// Request to warp to a random player with at least one ghost follower.
        /// </summary>
        private void OnWarpToRandomFollowedRequest(WarpToRandomFollowedRequestEvent msg, EntitySessionEventArgs args)
        {
            if (!CanGhostWarp(args.SenderSession, out var player))
            {
                Log.Warning($"User {args.SenderSession.Name} tried to warp to a random player with at least one ghost follower without being a ghost.");
                return;
            }

            var following = _followerQuery.CompOrNull(player)?.Following;
            if (_followerSystem.GetRandomGhostFollowed(except: following) is not { } target)
                return;

            SendGhostnadoResponse(player, args.SenderSession, msg.Warp, target);
        }

        private void SendGhostnadoResponse(EntityUid player, ICommonSession session, bool warp, EntityUid? target = null)
        {
            target ??= _followerSystem.GetMostGhostFollowed();

            if (warp && target is not null)
                _followerSystem.StartFollowingEntity(player, target.Value);

            var response = new GhostnadoResponseEvent(target is not null);
            RaiseNetworkEvent(response, session);
        }

        /// <summary>
        /// Request to warp to a random player.
        /// </summary>
        private void OnWarpToRandomRequest(WarpToRandomRequestEvent msg, EntitySessionEventArgs args)
        {
            if (!CanGhostWarp(args.SenderSession, out var player))
            {
                Log.Warning($"User {args.SenderSession.Name} tried to warp to a random player without being a ghost.");
                return;
            }

            var following = _followerQuery.CompOrNull(player)?.Following;
            // select player warps cuz no one wants to warp to places.
            if (GetPlayerWarps(following).ToArray() is not {} warps)
                return;
            if (warps.Length == 0)
                return;
            var warp = _random.Pick(warps);

            var target = GetEntity(warp.Entity);
            _followerSystem.StartFollowingEntity(player, target);
        }

        private void WarpTo(EntityUid uid, EntityUid target)
        {
            _adminLog.Add(LogType.GhostWarp, $"{ToPrettyString(uid)} ghost warped to {ToPrettyString(target)}");

            if ((TryComp(target, out WarpPointComponent? warp) && warp.Follow) || HasComp<MobStateComponent>(target))
            {
                _followerSystem.StartFollowingEntity(uid, target);
                return;
            }

            var xform = Transform(uid);
            _transformSystem.SetCoordinates(uid, xform, Transform(target).Coordinates);
            _transformSystem.AttachToGridOrMap(uid, xform);
            if (_physicsQuery.TryComp(uid, out var physics))
                _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
        }

        private IEnumerable<GhostWarp> GetLocationWarps()
        {
            var allQuery = AllEntityQuery<WarpPointComponent>();

            while (allQuery.MoveNext(out var uid, out var warp))
            {
                yield return new GhostWarp(GetNetEntity(uid), warp.Location == null ? Name(uid) : Loc.GetString(warp.Location), true);
            }
        }

        private IEnumerable<GhostWarp> GetPlayerWarps(EntityUid? except = null)
        {
            foreach (var player in _player.Sessions)
            {
                if (player.AttachedEntity is not {Valid: true} attached)
                    continue;

                if (attached == except) continue;

                TryComp<MindContainerComponent>(attached, out var mind);

                var jobName = _jobs.MindTryGetJobName(mind?.Mind);
                var playerInfo = $"{Comp<MetaDataComponent>(attached).EntityName} ({jobName})";

                if (_mobState.IsAlive(attached) || _mobState.IsCritical(attached))
                    yield return new GhostWarp(GetNetEntity(attached), playerInfo, false);
            }
        }

        #endregion

        private void OnEntityStorageInsertAttempt(EntityUid uid, GhostComponent comp, ref InsertIntoEntityStorageAttemptEvent args)
        {
            args.Cancelled = true;
        }

        private void OnToggleGhostVisibilityToAll(ToggleGhostVisibilityToAllEvent ev)
        {
            if (ev.Handled)
                return;

            ev.Handled = true;
            MakeVisible(true);
        }

        /// <summary>
        /// When the round ends, make all players able to see ghosts.
        /// </summary>
        public void MakeVisible(bool visible)
        {
            var entityQuery = EntityQueryEnumerator<GhostComponent, VisibilityComponent>();
            while (entityQuery.MoveNext(out var uid, out var _, out var vis))
            {
                if (!_tag.HasTag(uid, AllowGhostShownByEventTag))
                    continue;

                if (visible)
                {
                    _visibilitySystem.AddLayer((uid, vis), (int) VisibilityFlags.Normal, false);
                    _visibilitySystem.RemoveLayer((uid, vis), (int) VisibilityFlags.Ghost, false);
                }
                else
                {
                    _visibilitySystem.AddLayer((uid, vis), (int) VisibilityFlags.Ghost, false);
                    _visibilitySystem.RemoveLayer((uid, vis), (int) VisibilityFlags.Normal, false);
                }
                _visibilitySystem.RefreshVisibility(uid, visibilityComponent: vis);
            }
        }

        /// <summary>
        /// Raises a GhostBooEvent on a particular entity.
        /// </summary>
        /// <param name="target">The target of the action.</param>
        /// <param name="allowedIntensity">The permitted intensity of the response.</param>
        /// <returns>Whether or not the target had a response.</returns>
        public bool DoGhostBooEvent(EntityUid target, GhostBooIntensity allowedIntensity = GhostBooIntensity.Normal)
        {
            var ghostBoo = new GhostBooEvent(allowedIntensity);
            RaiseLocalEvent(target, ref ghostBoo, true);

            return ghostBoo.Handled;
        }

        /// <inheritdoc cref="SpawnGhost(Entity{MindComponent?},EntityCoordinates?,bool,EntProtoId?)"/>
        /// <param name="targetEntity">Entity whose position the ghost will be spawned at.</param>
        public EntityUid? SpawnGhost(Entity<MindComponent?> mind, EntityUid targetEntity,
            bool canReturn = false,
            EntProtoId? ghostProto = null)
        {
            _transformSystem.TryGetMapOrGridCoordinates(targetEntity, out var spawnPosition);
            return SpawnGhost(mind, spawnPosition, canReturn, ghostProto);
        }

        private bool IsValidSpawnPosition(EntityCoordinates? spawnPosition)
        {
            if (spawnPosition?.IsValid(EntityManager) != true)
                return false;

            // Test if the parent is being deleted
            return !TerminatingOrDeleted(spawnPosition.Value.EntityId);
        }

        /// <summary>
        /// Spawns a ghost for the given mind and transfers (or visits, if <paramref name="canReturn"/> is true) it.
        /// </summary>
        /// <param name="ghostProto">
        /// The ghost prototype to spawn. Defaults to <see cref="ServerGameTicker.ObserverPrototypeName"/>.
        /// </param>
        public EntityUid? SpawnGhost(Entity<MindComponent?> mind, EntityCoordinates? spawnPosition = null,
            bool canReturn = false,
            EntProtoId? ghostProto = null)
        {
            if (!Resolve(mind, ref mind.Comp))
                return null;

            // Test if the map or grid is being deleted
            if (spawnPosition == null || !IsValidSpawnPosition(spawnPosition))
            {
                // If it's bad, look for a valid point to spawn
                spawnPosition = _gameTicker.GetObserverSpawnPoint();

                // Make sure the new point is valid too
                if (!IsValidSpawnPosition(spawnPosition))
                {
                    Log.Error($"Fallback spawn position: {spawnPosition} provided for {mind.Comp.CharacterName} {ToPrettyString(mind)} was not valid.");
                    _minds.TransferTo(mind.Owner, null, createGhost: false, mind: mind.Comp);
                    return null;
                }
            }

            var ghost = SpawnAtPosition(ghostProto ?? ServerGameTicker.ObserverPrototypeName, spawnPosition.Value);
            var ghostComponent = Comp<GhostComponent>(ghost);

            if (TryComp<GhostSpriteStateComponent>(ghost, out var state))  // If more TryComps are added this should be turned into an event
            {
                _ghostState.SetGhostSprite((ghost, state), mind);
            }

            // Try setting the ghost entity name to either the character name or the player name.
            // If all else fails, it'll default to the default entity prototype name, "observer".
            // However, that should rarely happen.
            if (!string.IsNullOrWhiteSpace(mind.Comp.CharacterName))
                _metaData.SetEntityName(ghost, mind.Comp.CharacterName);
            else if (mind.Comp.UserId is { } userId && _player.TryGetSessionById(userId, out var session))
                _metaData.SetEntityName(ghost, session.Name);

            if (mind.Comp.TimeOfDeath.HasValue)
            {
                SetTimeOfDeath((ghost, ghostComponent), mind.Comp.TimeOfDeath!.Value);
            }

            SetCanReturnToBody((ghost, ghostComponent), canReturn);

            if (canReturn)
                _minds.Visit(mind.Owner, ghost, mind.Comp);
            else
                _minds.TransferTo(mind.Owner, ghost, mind: mind.Comp);
            Log.Debug($"Spawned ghost \"{ToPrettyString(ghost)}\" for {mind.Comp.CharacterName}.");

            // we changed the entity name above
            // we have to call this after the mind has been transferred since some mind roles modify the ghost's name
            _nameMod.RefreshNameModifiers(ghost);
            return ghost;
        }

        /// <summary>
        /// Checks whether the given entity is capable of ghosting.
        /// </summary>
        /// <param name="uid">The entity.</param>
        /// <param name="mindId">Their mind.</param>
        /// <returns>True if the entity is capable of ghosting, otherwise False.</returns>
        public bool CanEntityGhost(EntityUid uid, EntityUid? mindId = null)
        {
            // If no mind was provided we just use the last mind of the entity.
            // Technically that is still what decides ghosting at that point.
            if (mindId == null && _mind.TryGetLastMind(uid, out var mind))
            {
                if (mind.Value.Comp.PreventGhosting)
                    return false;

                mindId = mind.Value.Owner;
            }

            // Mindless entities, funnily enough, cannot ghost.
            if (mindId == null)
                return false;

            var entityCancelEv = new GhostAttemptEvent(mindId.Value);
            RaiseLocalEvent(uid, ref entityCancelEv);

            if (entityCancelEv.Cancelled)
                return false;

            return true;
        }

        public bool OnGhostAttempt(EntityUid mindId, bool canReturnGlobal, bool viaCommand = false, bool forced = false, MindComponent? mind = null)
        {
            if (!Resolve(mindId, ref mind))
                return false;

            var playerEntity = mind.CurrentEntity;

            if (playerEntity != null && viaCommand)
            {
                if (forced)
                    _adminLog.Add(LogType.Mind, $"{ToPrettyString(playerEntity.Value):player} was forced to ghost via command");
                else
                    _adminLog.Add(LogType.Mind, $"{ToPrettyString(playerEntity.Value):player} is attempting to ghost via command");
            }

            if (playerEntity != null && !forced && !CanEntityGhost(playerEntity.Value, mindId))
                return false;

            var handleEv = new GhostAttemptHandleEvent(mind, canReturnGlobal);
            RaiseLocalEvent(handleEv);

            // Something else has handled the ghost attempt for us! We return its result.
            if (handleEv.Handled)
                return handleEv.Result;

            if (mind.PreventGhosting && !forced)
            {
                if (_player.TryGetSessionById(mind.UserId, out var session)) // Logging is suppressed to prevent spam from ghost attempts caused by movement attempts
                {
                    _chatManager.DispatchServerMessage(session, Loc.GetString("comp-mind-ghosting-prevented"),
                        true);
                }

                return false;
            }

            if (TryComp<GhostComponent>(playerEntity, out var comp) && !comp.CanGhostInteract)
                return false;

            if (mind.VisitingEntity != default)
            {
                _mind.UnVisit(mindId, mind: mind);
            }

            var position = Exists(playerEntity)
                ? Transform(playerEntity.Value).Coordinates
                : _gameTicker.GetObserverSpawnPoint();

            if (position == default)
                return false;

            // Ok, so, this is the master place for the logic for if ghosting is "too cheaty" to allow returning.
            // There's no reason at this time to move it to any other place, especially given that the 'side effects required' situations would also have to be moved.
            // + If CharacterDeadPhysically applies, we're physically dead. Therefore, ghosting OK, and we can return (this is critical for gibbing)
            //   Note that we could theoretically be ICly dead and still physically alive and vice versa.
            //   (For example, a zombie could be dead ICly, but may retain memories and is definitely physically active)
            // + If we're in a mob that is critical, and we're supposed to be able to return if possible,
            //   we're succumbing - the mob is killed. Therefore, character is dead. Ghosting OK.
            //   (If the mob survives, that's a bug. Ghosting is kept regardless.)
            var canReturn = canReturnGlobal && _mind.IsCharacterDeadPhysically(mind);

            if (_configurationManager.GetCVar(CCVars.GhostKillCrit) &&
                canReturnGlobal &&
                TryComp(playerEntity, out MobStateComponent? mobState))
            {
                if (_mobState.IsCritical(playerEntity.Value, mobState))
                {
                    canReturn = true;

                    //todo: what if they dont breathe lol
                    //cry deeply

                    FixedPoint2 dealtDamage = 200;

                    if (TryComp<DamageableComponent>(playerEntity, out var damageable)
                        && TryComp<MobThresholdsComponent>(playerEntity, out var thresholds))
                    {
                        var playerDeadThreshold = _mobThresholdSystem.GetThresholdForState(playerEntity.Value, MobState.Dead, thresholds);
                        dealtDamage = playerDeadThreshold -
                                      _damageable.GetTotalDamage((playerEntity.Value, damageable));
                    }

                    DamageSpecifier damage = new(ProtoMan.Index(AsphyxiationDamageType), dealtDamage);

                    _damageable.ChangeDamage(playerEntity.Value, damage, true);
                }
            }

            if (playerEntity != null)
                _adminLog.Add(LogType.Mind, $"{ToPrettyString(playerEntity.Value):player} ghosted{(!canReturn ? " (non-returnable)" : "")}");

            var ghost = SpawnGhost((mindId, mind), position, canReturn);

            if (ghost == null)
                return false;

            return true;
        }
    }

    public sealed class GhostAttemptHandleEvent(MindComponent mind, bool canReturnGlobal) : HandledEntityEventArgs
    {
        public MindComponent Mind { get; } = mind;
        public bool CanReturnGlobal { get; } = canReturnGlobal;
        public bool Result { get; set; }
    }
}
