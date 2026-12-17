using System.Linq;
using Content.Server.GameTicking;
using Content.Server.Popups;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.CCVar;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.GameTicking;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Overlays;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.Sandbox;
using Robust.Server.Console;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Placement;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Sandbox
{
    public sealed partial class SandboxSystem : SharedSandboxSystem
    {
        [Dependency] private IConfigurationManager _cfgManager = default!;
        [Dependency] private IPlayerManager _playerManager = default!;
        [Dependency] private IConGroupController _conGroupController = default!;
        [Dependency] private IServerConsoleHost _host = default!;
        [Dependency] private SharedAccessSystem _access = default!;
        [Dependency] private InventorySystem _inventory = default!;
        [Dependency] private ItemSlotsSystem _slots = default!;
        [Dependency] private ServerGameTicker _ticker = default!;
        [Dependency] private SharedHandsSystem _handsSystem = default!;
        [Dependency] private IGameTiming _timing = default!;
        [Dependency] private PopupSystem _popupSystem = default!;

        private int _maxEntitySpawnsPerTimeFrame;
        private TimeSpan _entitySpawnWindow;

        private readonly Dictionary<NetUserId, Queue<TimeSpan>> _entitySpawnHistories = new();
        private readonly Dictionary<NetUserId, TimeSpan> _lastRateLimitHits = new();
        private readonly TimeSpan _spawnRateLimitHitCooldown = TimeSpan.FromSeconds(1);

        private bool _isSandboxEnabled;

        [ViewVariables(VVAccess.ReadWrite)]
        public bool IsSandboxEnabled
        {
            get => _isSandboxEnabled;
            set
            {
                _isSandboxEnabled = value;
                UpdateSandboxStatusForAll();
            }
        }

        public override void Initialize()
        {
            base.Initialize();
            SubscribeNetworkEvent<MsgSandboxRespawn>(SandboxRespawnReceived);
            SubscribeNetworkEvent<MsgSandboxGiveAccess>(SandboxGiveAccessReceived);
            SubscribeNetworkEvent<MsgSandboxGiveAghost>(SandboxGiveAghostReceived);
            SubscribeNetworkEvent<MsgSandboxSuicide>(SandboxSuicideReceived);
            SubscribeNetworkEvent<MsgSandboxThermalVision>(UpdateSandboxThermalVision);

            SubscribeLocalEvent<GameRunLevelChangedEvent>(GameTickerOnOnRunLevelChanged);

            _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;

            Subs.CVar(_cfgManager,
                CCVars.SandboxMaxEntitySpawnsPerTimeFrame,
                value => _maxEntitySpawnsPerTimeFrame = value,
                true);
            Subs.CVar(_cfgManager,
                CCVars.SandboxEntitySpawnTimeFrameLengthSeconds,
                value => _entitySpawnWindow = TimeSpan.FromSeconds(value),
                true);
        }

        public override void Shutdown()
        {
            base.Shutdown();
            _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
        }

        [SubscribeLocalEvent]
        private void OnPlacementAttempt(ref PlacementRequestAttemptEvent args)
        {
            var player = args.Session;

            if (_conGroupController.CanAdminPlace(player))
                return;

            if (!IsSandboxEnabled)
            {
                args.Cancelled = true;
                return;
            }

            if (args.Type != PlacementRequestType.PlaceEntities)
                return;

            var allowed = TryConsumeEntitySpawns(player.UserId, player, args.SpawnCount);

            if (allowed <= 0)
            {
                args.Cancelled = true;
                return;
            }

            if (allowed < args.SpawnCount)
                args.AllowedCount = allowed;
        }

        /// <summary>
        /// Consumes as many entity spawns as the rate limit allows and returns how many may be placed.
        /// </summary>
        private int TryConsumeEntitySpawns(NetUserId userId, ICommonSession player, int count)
        {
            if (count <= 0)
                return 0;

            var now = _timing.CurTime;

            if (_entitySpawnWindow <= TimeSpan.Zero || _maxEntitySpawnsPerTimeFrame <= 0)
                return count;

            if (_lastRateLimitHits.TryGetValue(userId, out var lastHit)
                && now - lastHit < _spawnRateLimitHitCooldown)
            {
                return 0;
            }

            if (!_entitySpawnHistories.TryGetValue(userId, out var recentSpawns))
            {
                recentSpawns = new Queue<TimeSpan>(_maxEntitySpawnsPerTimeFrame + 1);
                _entitySpawnHistories[userId] = recentSpawns;
            }

            while (recentSpawns.Count > 0 && now - recentSpawns.Peek() > _entitySpawnWindow)
            {
                recentSpawns.Dequeue();
            }

            var allowed = Math.Min(count, _maxEntitySpawnsPerTimeFrame - recentSpawns.Count);

            if (allowed <= 0)
            {
                ShowRateLimitPopup(userId, player, now);
                return 0;
            }

            for (var i = 0; i < allowed; i++)
            {
                recentSpawns.Enqueue(now);
            }

            if (allowed < count)
                ShowRateLimitPopup(userId, player, now);

            return allowed;
        }

        private void ShowRateLimitPopup(NetUserId userId, ICommonSession player, TimeSpan now)
        {
            _lastRateLimitHits[userId] = now;

            var uid = player.AttachedEntity;
            if (uid is not null)
            {
                _popupSystem.PopupEntity(Loc.GetString("sandbox-spawn-rate-reached-popup"),
                    uid.Value,
                    uid.Value,
                    PopupType.Medium);
            }
        }

        private void GameTickerOnOnRunLevelChanged(GameRunLevelChangedEvent obj)
        {
            // Automatically clear sandbox state when round resets.
            if (obj.New == GameRunLevel.PreRoundLobby)
            {
                IsSandboxEnabled = false;
                _entitySpawnHistories.Clear();
                _lastRateLimitHits.Clear();
            }
        }

        private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
        {
            if (e.NewStatus != SessionStatus.Connected || e.OldStatus != SessionStatus.Connecting)
                return;

            RaiseNetworkEvent(new MsgSandboxStatus { SandboxAllowed = IsSandboxEnabled }, e.Session.Channel);
        }

        private void SandboxRespawnReceived(MsgSandboxRespawn message, EntitySessionEventArgs args)
        {
            if (!IsSandboxEnabled)
                return;

            var player = _playerManager.GetSessionByChannel(args.SenderSession.Channel);
            if (player.AttachedEntity == null) return;

            _ticker.Respawn(player);
        }

        private void SandboxGiveAccessReceived(MsgSandboxGiveAccess message, EntitySessionEventArgs args)
        {
            if (!IsSandboxEnabled)
                return;

            var player = _playerManager.GetSessionByChannel(args.SenderSession.Channel);
            if (player.AttachedEntity is not { } attached)
            {
                return;
            }

            var allAccess = ProtoMan
                .EnumeratePrototypes<AccessLevelPrototype>()
                .Select(p => new ProtoId<AccessLevelPrototype>(p.ID)).ToList();

            if (_inventory.TryGetSlotEntity(attached, "id", out var slotEntity))
            {
                if (HasComp<AccessComponent>(slotEntity))
                {
                    UpgradeId(slotEntity.Value);
                }
                else if (TryComp<PdaComponent>(slotEntity, out var pda))
                {
                    if (pda.ContainedId is null)
                    {
                        var newID = CreateFreshId();
                        if (TryComp<ItemSlotsComponent>(slotEntity, out var itemSlots))
                        {
                            _slots.TryInsert(slotEntity.Value, pda.IdSlot, newID, null);
                        }
                    }
                    else
                    {
                        UpgradeId(pda.ContainedId!.Value);
                    }
                }
            }
            else if (TryComp<HandsComponent>(attached, out var hands))
            {
                var card = CreateFreshId();
                if (!_inventory.TryEquip(attached, card, "id", true, true))
                {
                    _handsSystem.PickupOrDrop(attached, card, handsComp: hands);
                }
            }

            void UpgradeId(EntityUid id)
            {
                _access.TrySetTags(id, allAccess);
            }

            EntityUid CreateFreshId()
            {
                var card = Spawn("CaptainIDCard", Transform(attached).Coordinates);
                UpgradeId(card);

                Comp<IdCardComponent>(card).FullName = MetaData(attached).EntityName;
                return card;
            }
        }

        private void SandboxGiveAghostReceived(MsgSandboxGiveAghost message, EntitySessionEventArgs args)
        {
            if (!IsSandboxEnabled)
                return;

            var player = _playerManager.GetSessionByChannel(args.SenderSession.Channel);

            _host.ExecuteCommand(player, _conGroupController.CanCommand(player, "aghost") ? "aghost" : "ghost");
        }

        private void SandboxSuicideReceived(MsgSandboxSuicide message, EntitySessionEventArgs args)
        {
            if (!IsSandboxEnabled)
                return;

            var player = _playerManager.GetSessionByChannel(args.SenderSession.Channel);
            _host.ExecuteCommand(player, "suicide");
        }

        private void UpdateSandboxStatusForAll()
        {
            RaiseNetworkEvent(new MsgSandboxStatus { SandboxAllowed = IsSandboxEnabled });
        }

        private void UpdateSandboxThermalVision(MsgSandboxThermalVision message, EntitySessionEventArgs args)
        {
            if (!IsSandboxEnabled)
                return;

            var ent = args.SenderSession.AttachedEntity;
            if (ent == null) return;
            if (HasComp<ThermalSightComponent>(ent))
                RemComp<ThermalSightComponent>(ent.Value);
            else
                EnsureComp<ThermalSightComponent>(ent.Value);
        }
    }
}
