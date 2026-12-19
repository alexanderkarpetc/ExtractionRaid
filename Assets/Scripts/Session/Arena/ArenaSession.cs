using System;
using System.Collections.Generic;
using System.IO;
using Adapters;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEngine;
using View.SpawnPoints;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Session
{
    /// <summary>
    /// Ties a local <see cref="RaidSession"/> to the other arena peers. Every peer simulates
    /// its own player; the host also simulates bots, crates and the score. Characters of other
    /// peers live in RaidState.Bots with <see cref="BotEntityState.Remote"/> set.
    /// Damage is decided by the peer that owns the victim. See docs/ai/arena.md.
    /// Wire records are in ArenaSession.Records.cs.
    /// </summary>
    public sealed partial class ArenaSession : IDisposable
    {
        enum Msg : byte
        {
            Hello = 1,
            TeamPick,
            Match,
            Kill,
            Characters,
            CharacterGone,
            Motion,
            Weapon,
            Vitals,
            Events,
            Hit,
            Loot,
        }

        struct InboundHit
        {
            public int Shooter;
            public HitSignal Signal;
            public ProjectileEntityState Projectile;
        }

        const int HostPeer = 0;
        const int Everyone = -1;
        const int OriginOffset = 1; // envelope: type, origin, target
        const int KillFeedSize = 6;
        const int MaxNameLength = 24;
        const string CratePrefabPath = "Environment/Prefabs/MCrate/ER_MCrate01";

        readonly IArenaLink _link;
        readonly ICoreDefinitionRegistry _registry;
        readonly Action<int> _useEIdRange;

        readonly HashSet<int> _peers = new(); // host only: clients that said hello
        readonly List<InboundHit> _inboundHits = new();
        readonly List<HitSignal> _singleHit = new(1);
        readonly HashSet<EId> _announced = new();
        readonly Dictionary<EId, int> _sentVitals = new();
        readonly List<RaidEvent> _outgoing = new();
        readonly List<BotEntityState> _newBots = new();
        readonly Dictionary<ArenaPointKind, List<Vector3>> _points = new();

        RaidState _raid;
        RaidEventBuffer _events;
        ArenaLootSync _loot;
        int _seenMatch;
        EId _sentWeaponId;
        int _sentWeaponVersion;
        float _nextMotionAt, _nextVitalsAt, _nextLootAt, _nextMatchAt;

        public ArenaState State { get; private set; }
        public ArenaLinkStatus LinkStatus => _link.Status;
        public string StatusText => _link.StatusText;
        public bool IsOnline => _link.Status == ArenaLinkStatus.Online;
        public bool CanInvite => _link.CanInvite;

        /// <summary>The connection is gone: the app starts a fresh raid on the next tick.</summary>
        public bool NeedsReset { get; private set; }

        public ArenaSession(IArenaLink link, ICoreDefinitionRegistry registry, Action<int> useEIdRange)
        {
            _link = link;
            _registry = registry;
            _useEIdRange = useEIdRange;
            _link.Ready += OnReady;
            _link.Closed += OnClosed;
            _link.PeerLeft += OnPeerLeft;
            _link.Received += OnReceived;

            // Puppets of remote players reuse the bot view, so they need a bot config.
            BotConstants.RegisterOrOverride(new BotTypeConfig(
                ArenaConstants.PlayerTypeId, "BotShell", default,
                maxHp: BotConstants.PlayerMaxHp,
                chaseSpeed: MovementSystem.MoveSpeed,
                visionRange: 0f, hearingRange: 0f,
                behaviors: default));
        }

        public void Dispose() => _link.Dispose();

        public void Bind(RaidState raid, RaidEventBuffer events)
        {
            _raid = raid;
            _events = events;
            _loot = new ArenaLootSync();
            State = new ArenaState();
            raid.Arena = State;

            NeedsReset = false;
            _peers.Clear();
            _inboundHits.Clear();
            _announced.Clear();
            _sentVitals.Clear();
            _seenMatch = 0;
            _sentWeaponId = EId.None;
            _nextMotionAt = _nextVitalsAt = _nextLootAt = _nextMatchAt = 0f;

            _points.Clear();
            foreach (ArenaPointKind kind in Enum.GetValues(typeof(ArenaPointKind)))
                _points[kind] = new List<Vector3>();
            foreach (var point in Object.FindObjectsByType<ArenaSpawnPoint>(FindObjectsSortMode.None))
                _points[point.kind].Add(point.transform.position);
            foreach (var pair in _points)
                if (pair.Value.Count == 0)
                    Debug.LogWarning($"[Arena] No {pair.Key} spawn points in the scene. " +
                                     "Run Raid > Arena > Build Playable Scene.");
        }

        // ── Menu actions ─────────────────────────────────────

        public void HostGame() => _link.Host(ArenaConstants.DefaultPort);
        public void JoinGame(string address) => _link.Join(address, ArenaConstants.DefaultPort);
        public void HostSteamGame() => _link.HostSteam();
        public void LeaveGame() => _link.Leave();
        public List<ArenaFriend> OnlineFriends() => _link.OnlineFriends();
        public bool Invite(ulong friend) => _link.Invite(friend);

        public void PickTeam(ArenaTeam team)
        {
            if (!IsOnline || team == ArenaTeam.None || State.LocalTeam != ArenaTeam.None) return;

            State.LocalTeam = team;
            State.RespawnAt = _raid.ElapsedTime;
            if (State.IsHost)
            {
                ArenaMatchSystem.FindPlayer(State, HostPeer).Team = team;
                SendMatch(Everyone);
            }
            else
            {
                Send(Msg.TeamPick, HostPeer, w => w.Write((byte)team));
            }
        }

        // ── Connection ───────────────────────────────────────

        void OnReady()
        {
            _useEIdRange(_link.LocalPeer);
            State.IsHost = _link.IsHost;
            State.LocalPeerId = _link.LocalPeer;

            if (!State.IsHost)
            {
                Send(Msg.Hello, HostPeer, w => w.WriteText(_link.LocalName));
                return;
            }

            AddPlayer(HostPeer, _link.LocalName);
            ArenaMatchSystem.StartMatch(State);
            _seenMatch = State.MatchIndex;
            ScheduleSpawns();
        }

        void ScheduleSpawns()
        {
            State.NextBotSpawnAt = _raid.ElapsedTime;
            State.NextCrateSpawnAt = _raid.ElapsedTime + ArenaConstants.FirstCrateDelay;
        }

        void AddPlayer(int peer, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) name = $"Player {peer + 1}";
            else if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);
            State.Players.Add(new ArenaPlayerState { PeerId = peer, Name = name });
        }

        void OnClosed() => NeedsReset = true;

        void OnPeerLeft(int peer)
        {
            _peers.Remove(peer);
            State.Players.RemoveAll(p => p.PeerId == peer);

            for (int i = _raid.Bots.Count - 1; i >= 0; i--)
            {
                var bot = _raid.Bots[i];
                if (!bot.IsRemote || bot.Remote.OwnerPeer != peer) continue;
                RemoveBot(i);
                SendGone(bot.Id);
            }
            SendMatch(Everyone);
        }

        // ── Raid tick hooks ──────────────────────────────────

        public void BeginTick()
        {
            _link.Tick();
            ArenaMotionSystem.Tick(_raid);
        }

        /// <summary>
        /// The shooter's peer detects hits, the victim's peer applies them. Keeps only hits by
        /// local shooters on local victims, forwards the rest and drops friendly fire.
        /// </summary>
        public void FilterHits(List<HitSignal> hits)
        {
            int local = State.LocalPeerId;
            for (int i = 0; i < hits.Count;)
            {
                var hit = hits[i];
                var projectile = FindProjectile(hit.ProjectileId);

                // Ids from before going online are scene destructibles. Nobody owns them:
                // every peer breaks its own copy with its own copy of the bullet.
                if (projectile != null && ArenaIds.PeerOf(hit.TargetId) < 0)
                {
                    i++;
                    continue;
                }

                if (projectile != null
                    && ArenaIds.PeerOf(projectile.OwnerId) == local
                    && !ArenaMatchSystem.IsFriendlyFire(State, projectile.OwnerId, hit.TargetId))
                {
                    int victimPeer = ArenaIds.PeerOf(hit.TargetId);
                    if (victimPeer == local)
                    {
                        RememberAttacker(hit.TargetId, projectile.OwnerId);
                        i++;
                        continue;
                    }

                    Send(Msg.Hit, victimPeer, w =>
                    {
                        w.WriteHit(in hit);
                        w.WriteProjectile(projectile);
                    });
                }

                if (projectile != null) RemoveProjectile(projectile);
                hits.RemoveAt(i);
            }
        }

        /// <summary>Hits reported by other peers on characters this peer owns.</summary>
        public void ApplyInboundHits(in RaidContext context)
        {
            foreach (var inbound in _inboundHits)
            {
                var target = inbound.Signal.TargetId;
                if (ArenaIds.PeerOf(target) != State.LocalPeerId) continue;
                if (!_raid.HealthMap.TryGetValue(target, out var health) || !health.IsAlive) continue;

                // Usually the cosmetic copy of the bullet is still in flight here.
                var projectile = FindProjectile(inbound.Signal.ProjectileId);
                if (projectile == null)
                {
                    projectile = inbound.Projectile;
                    _raid.Projectiles.Add(projectile);
                }

                RememberAttacker(target, projectile.OwnerId);
                float hpBefore = health.CurrentHp;
                int firstEvent = _events.All.Count;

                _singleHit.Clear();
                _singleHit.Add(inbound.Signal);
                DamageSystem.Tick(_raid, _singleHit, in context);

                if (State.EntityPeers.ContainsKey(projectile.OwnerId))
                    ReportToShooter(in inbound, hpBefore - health.CurrentHp, firstEvent);
                // A roll dodges the hit and leaves the bullet behind.
                if (_raid.Projectiles.Contains(projectile)) RemoveProjectile(projectile);
            }
            _inboundHits.Clear();
        }

        // DamageSystem confirms hits only for the local player, so do it here for the remote one.
        void ReportToShooter(in InboundHit inbound, float damage, int firstEvent)
        {
            for (int i = firstEvent; i < _events.All.Count; i++)
            {
                var e = _events.All[i];
                if (e.Type != RaidEventType.EntityHit || e.Id != inbound.Signal.TargetId) continue;

                bool headshot = e.CurrentHp > 0.5f;
                bool kill = e.MaxHp > 0.5f;
                bool ricochet = e.KillerId.Value == 1;

                var feedback = new RaidEventBuffer();
                feedback.HitConfirmed(kill, headshot, e.Damage, ricochet);
                feedback.DamageNumberSpawned(e.Position, damage, headshot && !ricochet, kill,
                    e.Direction, e.Damage, ricochet);
                SendEvents(inbound.Shooter, feedback.All);
                return;
            }
        }

        /// <param name="death">The EntityDied event.</param>
        /// <param name="bot">The dead bot or remote player, null for the local player.</param>
        public void OnCharacterDied(in RaidEvent death, BotEntityState bot)
        {
            if (State.IsHost)
            {
                bool isPlayer = bot == null || bot.Remote?.IsPlayer == true;
                var entry = ArenaMatchSystem.RegisterKill(
                    State, ResolveKiller(in death), death.Id, bot?.TypeId, _raid.ElapsedTime);
                if (isPlayer || entry.Points > 0)
                {
                    AddToFeed(entry);
                    Send(Msg.Kill, Everyone, w => WriteKill(w, entry));
                }
                SendMatch(Everyone);
            }

            if (bot != null)
            {
                _announced.Remove(death.Id);
                _sentVitals.Remove(death.Id);
                // A local bot still needs its armor entry: the corpse drops it next.
                if (bot.IsRemote) ForgetCharacter(death.Id);
                return;
            }

            DropCoolWeapon();
            RemoveLocalPlayer();
            State.RespawnAt = _raid.ElapsedTime + ArenaConstants.RespawnDelay;
        }

        public void EndTick()
        {
            if (!IsOnline) return;

            if (State.IsHost)
            {
                if (ArenaMatchSystem.TryRestart(State, _raid.ElapsedTime)) CheckNewMatch();
                ArenaSpawnSystem.Tick(_raid, _points[ArenaPointKind.Bot], _points[ArenaPointKind.Crate],
                    _registry, _events);
                RegisterCrateVisuals();
                AnnounceNewBots();
                if (Due(ref _nextMatchAt, ArenaConstants.MatchStateInterval)) SendMatch(Everyone);
            }

            TrySpawnLocalPlayer();
            SendWeaponChange();
            if (Due(ref _nextMotionAt, ArenaConstants.MotionInterval)) SendMotion();
            if (Due(ref _nextVitalsAt, ArenaConstants.VitalsInterval)) SendVitals();
            if (Due(ref _nextLootAt, ArenaConstants.LootInterval) && _loot.CollectChanges(_raid))
            {
                Send(Msg.Loot, Everyone, _loot.WriteChanges);
                _loot.CommitChanges();
            }
        }

        bool Due(ref float nextAt, float interval)
        {
            if (_raid.ElapsedTime < nextAt) return false;
            nextAt = _raid.ElapsedTime + interval;
            return true;
        }

        /// <summary>Sends this frame's combat events. Call after the views, before the buffer clears.</summary>
        public void FlushEvents()
        {
            if (!IsOnline) return;

            _outgoing.Clear();
            for (int i = 0; i < _events.All.Count; i++)
            {
                var e = _events.All[i];
                if (e.IsReplicated || !IsShared(in e)) continue;
                if (e.Type == RaidEventType.EntityDied)
                {
                    e.KillerId = ResolveKiller(in e);
                    State.LastAttackers.Remove(e.Id);
                }
                _outgoing.Add(e);
            }
            if (_outgoing.Count > 0) SendEvents(Everyone, _outgoing);
        }

        bool IsShared(in RaidEvent e)
        {
            switch (e.Type)
            {
                case RaidEventType.WeaponFired:
                case RaidEventType.EntityHit:
                case RaidEventType.EntityDamaged:
                case RaidEventType.EntityDied:
                case RaidEventType.ArmorBroken:
                    return ArenaIds.PeerOf(e.Id) == State.LocalPeerId;
                case RaidEventType.ProjectileSpawned:
                    return FindProjectile(e.Id) != null;
                case RaidEventType.ProjectileRicochet:
                    return true;
                case RaidEventType.ProjectileHit:
                    // Walls are hit by everyone's own copy of the bullet, bodies only by the owner.
                    return e.StringPayload != null
                        && (e.StringPayload.StartsWith("body", StringComparison.Ordinal)
                            || e.StringPayload.StartsWith("head", StringComparison.Ordinal));
                default:
                    return false;
            }
        }

        // ── Match ────────────────────────────────────────────

        void CheckNewMatch()
        {
            if (_seenMatch == State.MatchIndex) return;
            bool first = _seenMatch == 0;
            _seenMatch = State.MatchIndex;
            if (first) return;

            State.KillFeed.Clear();
            if (_raid.PlayerEntity != null)
            {
                var id = _raid.PlayerEntity.Id;
                RemoveLocalPlayer();
                SendGone(id);
            }
            State.RespawnAt = _raid.ElapsedTime;

            if (State.IsHost) ClearMap();
        }

        void ClearMap()
        {
            for (int i = _raid.Bots.Count - 1; i >= 0; i--)
            {
                if (_raid.Bots[i].IsRemote) continue;
                var id = _raid.Bots[i].Id;
                RemoveBot(i);
                SendGone(id);
            }
            for (int i = _raid.Lootables.Count - 1; i >= 0; i--)
                ArenaSpawnSystem.RemoveLootable(_raid, i, _events);
            foreach (var item in _raid.GroundItems) _events.GroundItemDespawned(item.Id);
            _raid.GroundItems.Clear();
            State.CrateSpawnTimes.Clear();
            ScheduleSpawns();
            SendMatch(Everyone);
        }

        EId ResolveKiller(in RaidEvent death)
        {
            if (death.KillerId.IsValid) return death.KillerId;
            return State.LastAttackers.TryGetValue(death.Id, out var attacker) ? attacker : EId.None;
        }

        void RememberAttacker(EId victim, EId attacker)
        {
            if (_raid.HealthMap.TryGetValue(victim, out var health) && health.IsAlive)
                State.LastAttackers[victim] = attacker;
        }

        void AddToFeed(ArenaKillEntry entry)
        {
            State.KillFeed.Add(entry);
            if (State.KillFeed.Count > KillFeedSize) State.KillFeed.RemoveAt(0);
        }

        // ── Characters ───────────────────────────────────────

        void TrySpawnLocalPlayer()
        {
            if (State.LocalTeam == ArenaTeam.None || State.MatchIndex == 0
                || State.Phase != ArenaPhase.Playing || _raid.PlayerEntity != null
                || _raid.ElapsedTime < State.RespawnAt)
                return;

            ArenaLoadoutSystem.FillPlayer(App.Instance.Player.Inventory, _registry, _raid.AllocateEId);
            PlayerSpawnSystem.SpawnPlayer(_raid, PickSpawnPosition(), _events,
                ArenaConstants.LevelId, BotConstants.PlayerMaxHp);

            var player = _raid.PlayerEntity;
            State.EntityPeers[player.Id] = State.LocalPeerId;
            _sentWeaponId = player.EquippedWeapon?.Id ?? EId.None;
            _sentWeaponVersion = player.EquippedWeapon?.ConfigVersion ?? 0;
            Send(Msg.Characters, Everyone, w =>
            {
                w.Write(1);
                WriteLocalPlayer(w);
            });
        }

        Vector3 PickSpawnPosition()
        {
            var points = _points[State.LocalTeam == ArenaTeam.Blue ? ArenaPointKind.Blue : ArenaPointKind.Red];
            return points.Count > 0 ? points[Random.Range(0, points.Count)] : Vector3.zero;
        }

        void DropCoolWeapon()
        {
            var inventory = App.Instance.Player.Inventory;
            ItemState best = null;
            foreach (var item in inventory.WeaponSlots) best = PickCooler(best, item);
            foreach (var item in inventory.Backpack) best = PickCooler(best, item);
            if (best == null) return;

            var position = _raid.PlayerEntity.Position;
            _raid.GroundItems.Add(GroundItemState.CreateWeapon(
                best.Id, best.DefinitionId, position, best.WeaponConfiguration));
            _events.GroundItemSpawned(best.Id, position, best.DefinitionId);
        }

        static ItemState PickCooler(ItemState best, ItemState item)
        {
            if (item == null || !item.HasWeaponConfiguration
                || !ArenaLoadoutSystem.IsCool(in item.WeaponConfiguration)) return best;
            return best == null || RaritySum(item) > RaritySum(best) ? item : best;
        }

        static int RaritySum(ItemState item)
            => (int)item.WeaponConfiguration.Payload.Rarity + (int)item.WeaponConfiguration.Delivery.Rarity;

        void RemoveLocalPlayer()
        {
            var id = _raid.PlayerEntity.Id;
            _raid.PlayerEntity = null;
            ForgetCharacter(id);
            _events.PlayerDespawned(id);
            App.Instance.Player.Inventory.ClearAll();
        }

        void RemoveBot(int index)
        {
            var id = _raid.Bots[index].Id;
            _raid.Bots.RemoveAt(index);
            ForgetCharacter(id);
            _events.BotDespawned(id);
        }

        // LastAttackers stays: FlushEvents still needs it to name the killer.
        void ForgetCharacter(EId id)
        {
            _raid.HealthMap.Remove(id);
            _raid.ArmorMap.Remove(id);
            _raid.StatusEffects.Remove(id);
            _announced.Remove(id);
            _sentVitals.Remove(id);
        }

        // ── Sending ──────────────────────────────────────────

        void Send(Msg type, int target, Action<BinaryWriter> body, bool reliable = true)
        {
            if (!IsOnline || (_link.IsHost && _peers.Count == 0)) return;

            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)type);
            w.Write(_link.LocalPeer);
            w.Write(target);
            body(w);
            w.Flush();
            Route(target, stream.ToArray(), reliable, exceptPeer: Everyone);
        }

        void Route(int target, byte[] data, bool reliable, int exceptPeer)
        {
            if (!_link.IsHost)
            {
                _link.Send(HostPeer, data, reliable);
                return;
            }

            if (target == Everyone)
            {
                foreach (int peer in _peers)
                    if (peer != exceptPeer) _link.Send(peer, data, reliable);
            }
            else if (_peers.Contains(target))
            {
                _link.Send(target, data, reliable);
            }
        }

        void SendGone(EId id) => Send(Msg.CharacterGone, Everyone, w => w.WriteId(id));

        void SendMatch(int target)
        {
            if (State.IsHost) Send(Msg.Match, target, WriteMatch);
        }

        void AnnounceNewBots()
        {
            _newBots.Clear();
            foreach (var bot in _raid.Bots)
                if (!bot.IsRemote && _announced.Add(bot.Id)) _newBots.Add(bot);
            if (_newBots.Count == 0) return;

            Send(Msg.Characters, Everyone, w =>
            {
                w.Write(_newBots.Count);
                foreach (var bot in _newBots) WriteBot(w, bot);
            });
        }

        void SendWorldTo(int peer)
        {
            SendMatch(peer);
            Send(Msg.Characters, peer, w =>
            {
                w.Write(_raid.Bots.Count + (_raid.PlayerEntity != null ? 1 : 0));
                if (_raid.PlayerEntity != null) WriteLocalPlayer(w);
                foreach (var bot in _raid.Bots) WriteBot(w, bot);
            });
            Send(Msg.Loot, peer, w => ArenaLootSync.WriteAll(w, _raid));
        }

        void SendMotion()
        {
            var batch = new List<(EId id, RemoteMotionSample motion)>();
            var player = _raid.PlayerEntity;
            if (player != null)
            {
                batch.Add((player.Id, new RemoteMotionSample
                {
                    Position = player.Position,
                    Velocity = player.Velocity,
                    Facing = player.FacingDirection,
                    Aim = player.AimDirection,
                    RollDirection = player.RollDirection,
                    IsRolling = player.IsRolling,
                    IsSprinting = player.IsSprinting,
                }));
            }
            foreach (var bot in _raid.Bots)
            {
                if (bot.IsRemote) continue;
                batch.Add((bot.Id, new RemoteMotionSample
                {
                    Position = bot.Position,
                    Velocity = bot.Velocity,
                    Facing = bot.FacingDirection,
                    Aim = bot.AimDirection,
                    RollDirection = bot.RollDirection,
                    IsRolling = bot.IsRolling,
                }));
            }

            for (int start = 0; start < batch.Count; start += ArenaConstants.MotionBatch)
            {
                int from = start;
                int count = Mathf.Min(ArenaConstants.MotionBatch, batch.Count - start);
                Send(Msg.Motion, Everyone, w =>
                {
                    w.Write(count);
                    for (int i = from; i < from + count; i++)
                    {
                        var motion = batch[i].motion;
                        w.WriteId(batch[i].id);
                        w.WriteMotion(in motion);
                    }
                }, reliable: false);
            }
        }

        void SendWeaponChange()
        {
            var player = _raid.PlayerEntity;
            if (player == null) return;

            var weapon = player.EquippedWeapon;
            var weaponId = weapon?.Id ?? EId.None;
            int version = weapon?.ConfigVersion ?? 0;
            if (weaponId == _sentWeaponId && version == _sentWeaponVersion) return;

            _sentWeaponId = weaponId;
            _sentWeaponVersion = version;
            Send(Msg.Weapon, Everyone, w =>
            {
                w.WriteId(player.Id);
                WriteHeldWeapon(w, weapon);
            });
        }

        // Damage travels with its event; this covers healing and armor.
        void SendVitals()
        {
            if (_raid.PlayerEntity != null) SendVitals(_raid.PlayerEntity.Id);
            foreach (var bot in _raid.Bots)
                if (!bot.IsRemote) SendVitals(bot.Id);
        }

        void SendVitals(EId id)
        {
            if (!_raid.HealthMap.TryGetValue(id, out var health) || !health.IsAlive) return;

            _raid.ArmorMap.TryGetValue(id, out var armor);
            int hash = HashCode.Combine(health.CurrentHp, health.MaxHp,
                armor?.Helmet?.CurrentDurability ?? -1f, armor?.BodyArmor?.CurrentDurability ?? -1f);
            if (_sentVitals.TryGetValue(id, out int sent) && sent == hash) return;

            _sentVitals[id] = hash;
            Send(Msg.Vitals, Everyone, w =>
            {
                w.WriteId(id);
                WriteVitals(w, id);
            });
        }

        void SendEvents(int target, IReadOnlyList<RaidEvent> events)
        {
            Send(Msg.Events, target, w =>
            {
                w.Write(events.Count);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    w.WriteEvent(in e);
                    if (e.Type == RaidEventType.ProjectileSpawned)
                        w.WriteProjectile(FindProjectile(e.Id));
                }
            });
        }

        // ── Receiving ────────────────────────────────────────

        void OnReceived(int sender, byte[] data)
        {
            try
            {
                using var r = new BinaryReader(new MemoryStream(data));
                var type = (Msg)r.ReadByte();
                int origin = r.ReadInt32();
                int target = r.ReadInt32();

                if (_link.IsHost)
                {
                    if (type == Msg.Match || type == Msg.Kill) return; // only the host keeps score
                    if (type != Msg.Hello && !_peers.Contains(sender)) return;

                    origin = sender;
                    BitConverter.GetBytes(sender).CopyTo(data, OriginOffset);
                    if (target != HostPeer)
                        Route(target, data, reliable: type != Msg.Motion, exceptPeer: sender);
                    if (target != HostPeer && target != Everyone) return;
                }

                Handle(type, origin, r);
            }
            catch (EndOfStreamException)
            {
                Debug.LogWarning($"[Arena] Broken message from peer {sender}. Different builds?");
            }
        }

        void Handle(Msg type, int origin, BinaryReader r)
        {
            switch (type)
            {
                case Msg.Hello:
                    if (!State.IsHost || !_peers.Add(origin)) return;
                    AddPlayer(origin, r.ReadText());
                    SendWorldTo(origin);
                    SendMatch(Everyone);
                    break;

                case Msg.TeamPick:
                {
                    var player = State.IsHost ? ArenaMatchSystem.FindPlayer(State, origin) : null;
                    if (player == null) return;
                    player.Team = (ArenaTeam)r.ReadByte();
                    SendMatch(Everyone);
                    break;
                }

                case Msg.Match:
                    ReadMatch(r);
                    CheckNewMatch();
                    break;

                case Msg.Kill:
                    AddToFeed(ReadKill(r));
                    break;

                case Msg.Characters:
                    for (int n = r.ReadInt32(); n > 0; n--) ReadCharacter(r);
                    break;

                case Msg.CharacterGone:
                {
                    var id = r.ReadId();
                    int index = _raid.Bots.FindIndex(b => b.Id == id);
                    if (index >= 0 && _raid.Bots[index].IsRemote) RemoveBot(index);
                    break;
                }

                case Msg.Motion:
                    for (int n = r.ReadInt32(); n > 0; n--)
                    {
                        var moved = FindBot(r.ReadId());
                        var sample = r.ReadMotion(_raid.ElapsedTime);
                        if (moved != null && moved.IsRemote) moved.Remote.Samples.Add(sample);
                    }
                    break;

                case Msg.Weapon:
                {
                    var holder = FindBot(r.ReadId());
                    var weapon = ReadHeldWeapon(r);
                    if (holder != null && holder.IsRemote) holder.Weapon = weapon;
                    break;
                }

                case Msg.Vitals:
                {
                    var id = r.ReadId();
                    ReadVitals(r, id);
                    break;
                }

                case Msg.Events:
                    for (int n = r.ReadInt32(); n > 0; n--) ApplyEvent(r);
                    break;

                case Msg.Hit:
                    _inboundHits.Add(new InboundHit
                    {
                        Shooter = origin,
                        Signal = r.ReadHit(),
                        Projectile = r.ReadProjectile(_raid.ElapsedTime),
                    });
                    break;

                case Msg.Loot:
                    _loot.Apply(r, _raid, _events);
                    RegisterCrateVisuals();
                    break;
            }
        }

        // The event goes into the local buffer: views and death handling then work as usual.
        void ApplyEvent(BinaryReader r)
        {
            var e = r.ReadEvent();
            switch (e.Type)
            {
                case RaidEventType.ProjectileSpawned:
                    _raid.Projectiles.Add(r.ReadProjectile(_raid.ElapsedTime));
                    break;

                case RaidEventType.WeaponFired:
                {
                    var shooter = FindBot(e.Id);
                    if (shooter?.Weapon != null) shooter.Weapon.LastFireTime = _raid.ElapsedTime;
                    break;
                }

                case RaidEventType.EntityDamaged:
                {
                    if (_raid.HealthMap.TryGetValue(e.Id, out var health))
                    {
                        health.CurrentHp = e.CurrentHp;
                        health.MaxHp = e.MaxHp;
                    }
                    break;
                }

                case RaidEventType.EntityDied:
                {
                    if (_raid.HealthMap.TryGetValue(e.Id, out var health))
                    {
                        health.CurrentHp = 0f;
                        health.IsAlive = false;
                    }
                    break;
                }

                case RaidEventType.ArmorBroken:
                {
                    if (_raid.ArmorMap.TryGetValue(e.Id, out var armor))
                    {
                        var broken = e.Damage > 0.5f ? armor.Helmet : armor.BodyArmor;
                        if (broken != null) broken.CurrentDurability = 0f;
                    }
                    break;
                }
            }
            _events.Append(in e);
        }

        // ── Helpers ──────────────────────────────────────────

        void RegisterCrateVisuals()
        {
            foreach (var e in _events.All)
                if (e.Type == RaidEventType.LootableSpawned && e.StringPayload == ArenaConstants.CrateTypeId)
                    ContainerVisualRegistry.Register(e.Position, Resources.Load<GameObject>(CratePrefabPath));
        }

        BotEntityState FindBot(EId id)
        {
            foreach (var bot in _raid.Bots)
                if (bot.Id == id) return bot;
            return null;
        }

        ProjectileEntityState FindProjectile(EId id)
        {
            foreach (var projectile in _raid.Projectiles)
                if (projectile.Id == id) return projectile;
            return null;
        }

        void RemoveProjectile(ProjectileEntityState projectile)
        {
            _raid.Projectiles.Remove(projectile);
            _events.ProjectileDespawned(projectile.Id);
        }
    }
}
