using System.Collections.Generic;
using System.IO;
using Constants;
using NUnit.Framework;
using Session;
using State;
using Systems;
using Systems.Bot;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    public class ArenaRulesTests
    {
        static readonly EId Blue1 = new(ArenaIds.FirstOf(0) + 1);
        static readonly EId Blue2 = new(ArenaIds.FirstOf(1) + 1);
        static readonly EId Red1 = new(ArenaIds.FirstOf(2) + 1);
        static readonly EId Bot = new(ArenaIds.FirstOf(0) + 50);

        static ArenaState CreateMatch()
        {
            var arena = new ArenaState { IsHost = true };
            AddPlayer(arena, 0, Blue1, ArenaTeam.Blue);
            AddPlayer(arena, 1, Blue2, ArenaTeam.Blue);
            AddPlayer(arena, 2, Red1, ArenaTeam.Red);
            ArenaMatchSystem.StartMatch(arena);
            return arena;
        }

        static void AddPlayer(ArenaState arena, int peer, EId entity, ArenaTeam team)
        {
            arena.Players.Add(new ArenaPlayerState { PeerId = peer, Name = $"P{peer}", Team = team });
            arena.EntityPeers[entity] = peer;
        }

        // ── Score ────────────────────────────────────────────

        [Test]
        public void Kill_EnemyPlayer_GivesTenPoints()
        {
            var arena = CreateMatch();

            var entry = ArenaMatchSystem.RegisterKill(arena, Blue1, Red1, null, 0f);

            Assert.AreEqual(10, entry.Points);
            Assert.AreEqual(10, arena.BlueScore);
            Assert.AreEqual(0, arena.RedScore);
            Assert.AreEqual(1, ArenaMatchSystem.FindPlayer(arena, Red1).Deaths);
        }

        [Test]
        public void Kill_Bot_GivesOnePoint()
        {
            var arena = CreateMatch();

            ArenaMatchSystem.RegisterKill(arena, Red1, Bot, "Scav", 0f);

            Assert.AreEqual(1, arena.RedScore);
        }

        [Test]
        public void Kill_TeammateSelfOrByBot_GivesNothing()
        {
            var arena = CreateMatch();

            ArenaMatchSystem.RegisterKill(arena, Blue1, Blue2, null, 0f);
            ArenaMatchSystem.RegisterKill(arena, Blue1, Blue1, null, 0f);
            ArenaMatchSystem.RegisterKill(arena, Bot, Red1, null, 0f);

            Assert.AreEqual(0, arena.BlueScore);
            Assert.AreEqual(0, arena.RedScore);
        }

        [Test]
        public void Match_EndsAtTarget_IgnoresLateKills_ThenRestarts()
        {
            var arena = CreateMatch();
            for (int i = 0; i < 10; i++)
                ArenaMatchSystem.RegisterKill(arena, Red1, Blue1, null, 5f);

            Assert.AreEqual(ArenaPhase.Ended, arena.Phase);
            Assert.AreEqual(ArenaTeam.Red, arena.Winner);

            ArenaMatchSystem.RegisterKill(arena, Blue1, Red1, null, 6f);
            Assert.AreEqual(0, arena.BlueScore);

            Assert.IsFalse(ArenaMatchSystem.TryRestart(arena, 5f));
            Assert.IsTrue(ArenaMatchSystem.TryRestart(arena, 5f + ArenaConstants.RestartDelay));
            Assert.AreEqual(ArenaPhase.Playing, arena.Phase);
            Assert.AreEqual(0, arena.RedScore);
        }

        [Test]
        public void FriendlyFire_CoversTeammatesAndBots()
        {
            var arena = CreateMatch();
            var otherBot = new EId(Bot.Value + 1);

            Assert.IsTrue(ArenaMatchSystem.IsFriendlyFire(arena, Blue1, Blue2));
            Assert.IsTrue(ArenaMatchSystem.IsFriendlyFire(arena, Bot, otherBot));
            Assert.IsFalse(ArenaMatchSystem.IsFriendlyFire(arena, Blue1, Red1));
            Assert.IsFalse(ArenaMatchSystem.IsFriendlyFire(arena, Bot, Red1));
            Assert.IsFalse(ArenaMatchSystem.IsFriendlyFire(arena, Red1, Bot));
        }

        [Test]
        public void Ids_TellTheOwnerPeer()
        {
            Assert.AreEqual(0, ArenaIds.PeerOf(Blue1));
            Assert.AreEqual(2, ArenaIds.PeerOf(Red1));
            Assert.Less(ArenaIds.PeerOf(new EId(42)), 0);
        }

        // ── Loadout ──────────────────────────────────────────

        [Test]
        public void StarterGuns_AreWeakOrMedium_CoolGunsAreRareOrBetter()
        {
            for (float roll = 0f; roll <= 1f; roll += 0.05f)
            {
                Assert.LessOrEqual(ArenaLoadoutSystem.PickStarterRarity(roll), RarityTier.Uncommon);
                Assert.GreaterOrEqual(ArenaLoadoutSystem.PickCoolRarity(roll), RarityTier.Rare);
            }
        }

        // ── Motion ───────────────────────────────────────────

        [Test]
        public void Motion_InterpolatesThenStopsWhenPacketsAreLate()
        {
            var samples = new List<RemoteMotionSample>
            {
                new() { Time = 1f, Position = Vector3.zero, Facing = Vector3.forward, Aim = Vector3.forward },
                new()
                {
                    Time = 2f, Position = Vector3.right * 2f, Velocity = Vector3.right * 2f,
                    Facing = Vector3.forward, Aim = Vector3.forward,
                },
            };

            Assert.IsTrue(ArenaMotionSystem.TryEvaluate(samples, 1.5f, out var middle));
            Assert.AreEqual(1f, middle.Position.x, 0.001f);

            ArenaMotionSystem.TryEvaluate(samples, 10f, out var late);
            Assert.AreEqual(2f + 2f * ArenaConstants.MaxExtrapolation, late.Position.x, 0.001f);
        }

        // ── Bots ─────────────────────────────────────────────

        [Test]
        public void Bot_TargetsRemotePlayer_WhenLocalPlayerIsGone()
        {
            var state = EditModeTestsUtils.CreateStateWithPlayer(Vector3.zero);
            state.PlayerEntity = null;
            state.Arena = new ArenaState { IsHost = true };
            BotSpawnSystem.SpawnBot(state, "Scav", Vector3.zero, new[] { Vector3.zero }, new FakeRaidEvents());
            var bot = state.Bots[0];
            bot.FacingDirection = Vector3.forward;

            var remote = BotEntityState.Create(Red1, ArenaConstants.PlayerTypeId,
                new Vector3(0f, 0f, 5f), new[] { Vector3.zero });
            remote.Remote = new RemoteCharacterState { OwnerPeer = 2, IsPlayer = true };
            state.Bots.Add(remote);
            state.HealthMap[Red1] = HealthState.Create(100f);

            var context = TestContextFactory.Create();
            for (int i = 0; i < 3; i++)
            {
                bot.Blackboard.PerceptionTimer = 0f;
                BotPerceptionSystem.Tick(state, in context);
            }

            Assert.IsTrue(bot.Blackboard.HasTarget);
            Assert.IsFalse(remote.Blackboard.HasTarget, "AI must not drive remote characters");
        }

        // ── Wire ─────────────────────────────────────────────

        [Test]
        public void Codec_ItemSurvivesRoundTrip()
        {
            var weapon = new WeaponConfiguration(
                new PayloadCoreInstance("LaserCharge", RarityTier.Epic),
                new DeliveryCoreInstance("Scatter", RarityTier.Rare), null, 7) { AmmoId = "Ammo_EnergyShotgun_Ultra" };
            var source = ItemState.CreateWeapon(new EId(123), "Weapon", weapon);

            using var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.WriteItem(source);
            writer.WriteItem(null);
            stream.Position = 0;
            var reader = new BinaryReader(stream);
            var copy = reader.ReadItem();

            Assert.AreEqual(source.Id, copy.Id);
            Assert.AreEqual("LaserCharge", copy.WeaponConfiguration.Payload.DefinitionId);
            Assert.AreEqual(RarityTier.Epic, copy.WeaponConfiguration.Payload.Rarity);
            Assert.AreEqual("Scatter", copy.WeaponConfiguration.Delivery.DefinitionId);
            Assert.AreEqual(7, copy.WeaponConfiguration.AmmoInMagazine);
            Assert.AreEqual("Ammo_EnergyShotgun_Ultra", copy.WeaponConfiguration.AmmoId);
            Assert.IsNull(reader.ReadItem());
            Assert.AreEqual(stream.Length, stream.Position);
        }

        [Test]
        public void LootSync_SendsNewCrate_ThenItsRemoval()
        {
            var host = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var client = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var hostSync = new ArenaLootSync();
            var clientSync = new ArenaLootSync();
            var inventory = new InventoryState();
            inventory.Backpack[0] = ItemState.Create(new EId(900), "Medkit");
            host.Lootables.Add(LootableContainerState.Create(
                new EId(901), Vector3.one, ArenaConstants.CrateTypeId, inventory, isContainer: true));

            Assert.IsTrue(Exchange(hostSync, host, clientSync, client));
            Assert.AreEqual(1, client.Lootables.Count);
            Assert.AreEqual("Medkit", client.Lootables[0].Inventory.Backpack[0].DefinitionId);
            Assert.IsFalse(clientSync.CollectChanges(client), "received loot must not be sent back");

            host.Lootables.Clear();
            Assert.IsTrue(Exchange(hostSync, host, clientSync, client));
            Assert.AreEqual(0, client.Lootables.Count);
        }

        static bool Exchange(ArenaLootSync from, RaidState fromState, ArenaLootSync to, RaidState toState)
        {
            if (!from.CollectChanges(fromState)) return false;
            using var stream = new MemoryStream();
            from.WriteChanges(new BinaryWriter(stream));
            from.CommitChanges();
            stream.Position = 0;
            to.Apply(new BinaryReader(stream), toState, new FakeRaidEvents());
            return true;
        }
    }
}
