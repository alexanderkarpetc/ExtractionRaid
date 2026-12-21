using System;
using System.Collections.Generic;
using Adapters;
using ApplicationCore;
using NUnit.Framework;
using Session;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>A host and a client in one process, joined by an in-memory link.</summary>
    [TestFixture]
    public class ArenaSessionTests
    {
        sealed class LoopbackLink : IArenaLink
        {
            public LoopbackLink Other;
            readonly int _peer;

            public LoopbackLink(int peer) => _peer = peer;

            public string LocalName { get; set; }
            public bool CanInvite => false;
            public bool HostSteam() => false;
            public void Tick() { }
            public List<ArenaFriend> OnlineFriends() => new();
            public bool Invite(ulong friend) => false;

            public ArenaLinkStatus Status { get; private set; }
            public bool IsHost => _peer == 0;
            public int LocalPeer => _peer;
            public string StatusText => "";

            public event Action Ready;
            public event Action Closed;
            public event Action<int> PeerLeft;
            public event Action<int, byte[]> Received;

            public bool Host(ushort port) => GoOnline();
            public bool Join(string address, ushort port) => GoOnline();

            bool GoOnline()
            {
                Status = ArenaLinkStatus.Online;
                Ready?.Invoke();
                return true;
            }

            public void Leave()
            {
                Status = ArenaLinkStatus.Offline;
                Closed?.Invoke();
                Other.PeerLeft?.Invoke(_peer);
            }

            public void Send(int peer, byte[] data, bool reliable)
                => Other.Received?.Invoke(_peer, (byte[])data.Clone());

            public void Dispose() { }
        }

        sealed class Peer
        {
            int _nextId;
            public readonly RaidEventBuffer Events = new();
            public readonly RaidState Raid;
            public readonly ArenaSession Arena;

            public Peer(IArenaLink link)
            {
                Raid = RaidState.Create(() => new EId(++_nextId));
                Arena = new ArenaSession(link, App.Instance.CoreDefinitions,
                    peer => _nextId = ArenaIds.FirstOf(peer));
                Arena.Bind(Raid, Events);
            }

            public void Tick(float deltaTime = 0.3f)
            {
                Arena.BeginTick();
                Arena.EndTick();
                Raid.ElapsedTime += deltaTime;
                Arena.FlushEvents();
                Events.Clear();
            }
        }

        Peer _host;
        Peer _client;
        LoopbackLink _clientLink;

        [SetUp]
        public void SetUp()
        {
            EditModeTestsUtils.EnsureAppForTests();
            var hostLink = new LoopbackLink(0);
            _clientLink = new LoopbackLink(1) { LocalName = "Client" };
            hostLink.Other = _clientLink;
            _clientLink.Other = hostLink;

            _host = new Peer(hostLink);
            _client = new Peer(_clientLink);
            _host.Arena.HostGame();
            _client.Arena.JoinGame("127.0.0.1");
            _host.Arena.PickTeam(ArenaTeam.Blue);
            _client.Arena.PickTeam(ArenaTeam.Red);
            _host.Tick();
            _client.Tick();
        }

        [TearDown]
        public void TearDown() => EditModeTestsUtils.ResetApp();

        [Test]
        public void BothPlayersSpawn_AndSeeEachOther()
        {
            Assert.IsNotNull(_host.Raid.PlayerEntity);
            Assert.IsNotNull(_client.Raid.PlayerEntity);
            Assert.AreEqual(1, _host.Raid.Bots.Count);
            Assert.AreEqual(1, _client.Raid.Bots.Count);
            Assert.AreEqual(_client.Raid.PlayerEntity.Id, _host.Raid.Bots[0].Id);
            Assert.AreEqual(_host.Raid.PlayerEntity.Id, _client.Raid.Bots[0].Id);
            Assert.AreEqual(ArenaTeam.Blue, _client.Raid.Bots[0].Team);
            Assert.AreEqual(2, _client.Arena.State.Players.Count);
            Assert.AreEqual("Player 1", _client.Raid.Bots[0].DisplayName);
            Assert.AreEqual("Client", _host.Raid.Bots[0].DisplayName);
        }

        [Test]
        public void ClientHit_IsAppliedByTheVictimsPeer()
        {
            var victim = _host.Raid.PlayerEntity.Id;
            var hits = ShootAt(victim);

            _client.Arena.FilterHits(hits);
            var context = TestContextFactory.Create(events: _host.Events);
            _host.Arena.ApplyInboundHits(in context);

            Assert.AreEqual(0, hits.Count, "the shooter must not apply the damage");
            Assert.Less(_host.Raid.HealthMap[victim].CurrentHp, 100f);
            Assert.AreEqual(_client.Raid.PlayerEntity.Id, _host.Arena.State.LastAttackers[victim]);
        }

        [Test]
        public void HitOnSceneObject_StaysLocal()
        {
            var hits = ShootAt(new EId(5));

            _client.Arena.FilterHits(hits);

            Assert.AreEqual(1, hits.Count);
        }

        [Test]
        public void Kill_ScoresOnBothPeers()
        {
            var death = new RaidEvent
            {
                Type = RaidEventType.EntityDied,
                Id = _host.Raid.PlayerEntity.Id,
                KillerId = _client.Raid.PlayerEntity.Id,
            };

            _host.Arena.OnCharacterDied(in death, null);

            Assert.IsNull(_host.Raid.PlayerEntity);
            Assert.AreEqual(10, _host.Arena.State.RedScore);
            Assert.AreEqual(10, _client.Arena.State.RedScore);
            Assert.AreEqual(1, _client.Arena.State.KillFeed.Count);
        }

        [Test]
        public void ClientLeaves_HostRemovesItsPlayer()
        {
            _clientLink.Leave();

            Assert.AreEqual(0, _host.Raid.Bots.Count);
            Assert.AreEqual(1, _host.Arena.State.Players.Count);
            Assert.IsTrue(_client.Arena.NeedsReset);
        }

        List<HitSignal> ShootAt(EId target)
        {
            var bullet = new ProjectileEntityState
            {
                Id = _client.Raid.AllocateEId(),
                OwnerId = _client.Raid.PlayerEntity.Id,
                Direction = Vector3.forward,
                Damage = 20f,
                HeadshotDamageMultiplier = 1f,
            };
            _client.Raid.Projectiles.Add(bullet);
            return new List<HitSignal>
            {
                new() { ProjectileId = bullet.Id, TargetId = target, Damage = 20f },
            };
        }
    }
}
