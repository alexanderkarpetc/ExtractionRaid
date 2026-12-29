using System.Collections.Generic;
using Constants;
using NUnit.Framework;
using State;
using Systems;
using Systems.Bot;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    public class BotBossAbilityTests
    {
        const float Step = 0.05f;

        static readonly WeaponConfiguration Rifle = new(
            new PayloadCoreInstance("BallisticRound", RarityTier.Common),
            new DeliveryCoreInstance("Auto", RarityTier.Common), null, 30);

        FakeNavMeshAdapter _navMesh;

        [SetUp]
        public void SetUp() => _navMesh = new FakeNavMeshAdapter();

        [TearDown]
        public void TearDown() => EditModeTestsUtils.ResetApp();

        // Player at the origin, boss ten metres north of it, already in a fight.
        static RaidState CreateFight(BotTypeConfig config, out BotEntityState boss)
        {
            BotConstants.RegisterOrOverride(config);
            var state = EditModeTestsUtils.CreateStateWithPlayer(Vector3.zero);
            state.HealthMap[state.PlayerEntity.Id] = HealthState.Create(100f);
            state.ElapsedTime = 10f;
            var position = new Vector3(0f, 0f, 10f);
            boss = BotSpawnSystem.SpawnBot(state, config.TypeId, position, new[] { position }, new FakeRaidEvents());
            boss.FacingDirection = Vector3.back;
            Notice(state, boss);
            return state;
        }

        static void Notice(RaidState state, BotEntityState bot)
        {
            var bb = bot.Blackboard;
            bb.HasTarget = bb.CanSeeTarget = bb.IsAlert = true;
            bb.TargetEId = state.PlayerEntity.Id;
            bb.LastKnownTargetPos = state.PlayerEntity.Position;
            bb.DistanceToTarget = Vector3.Distance(bot.Position, state.PlayerEntity.Position);
            bb.LastCanSeeTime = state.ElapsedTime;
        }

        void Run(RaidState state, float seconds)
        {
            var ctx = TestContextFactory.Create(deltaTime: Step, navMesh: _navMesh, events: new FakeRaidEvents());
            for (float time = 0f; time < seconds; time += Step)
            {
                BotSquadSystem.Tick(state, in ctx);
                BotBrainSystem.Tick(state, in ctx);
                BotMovementSystem.Tick(state, in ctx);
                BotCombatSystem.Tick(state, in ctx);
                state.ElapsedTime += Step;
            }
        }

        static BotTypeConfig Charger() => new("TestCharger", "BotShell", Rifle, engageRange: 7f,
            behaviors: BotBehaviorFlags.Charge);

        [Test]
        public void Charge_ClosesTheDistanceWithoutDamage()
        {
            var state = CreateFight(Charger(), out var boss);

            Run(state, 1.5f);

            Assert.AreEqual(100f, state.HealthMap[state.PlayerEntity.Id].CurrentHp, 0.01f);
            Assert.AreEqual(BotAbilityConfig.Default.ChargeStopDistance, boss.Position.z, 0.7f);
            Assert.AreEqual(BotAbilityPhase.None, boss.Ability.Phase);
            Assert.AreEqual(0f, boss.Velocity.magnitude, 0.01f);
        }

        [Test]
        public void Charge_StopsAtAnObstacle()
        {
            var state = CreateFight(Charger(), out var boss);
            _navMesh.Walkable = point => point.z > 5f;

            Run(state, 1.5f);

            Assert.Greater(boss.Position.z, 4.9f);
            Assert.AreEqual(BotAbilityPhase.None, boss.Ability.Phase);
        }

        [Test]
        public void Snipe_SeriesFiresFasterThanTheGunAlone()
        {
            var abilities = new BotAbilityConfig { SnipeShots = 3, SnipeFollowUpTime = 0.6f };
            var state = CreateFight(new BotTypeConfig("TestSniperSeries", "BotShell", Rifle, engageRange: 16f,
                accuracy: 1f, magazineSize: 6, behaviors: BotBehaviorFlags.Snipe, abilities: abilities), out var boss);

            Run(state, abilities.SnipeAimTime + 2f * abilities.SnipeFollowUpTime + 0.3f);

            Assert.AreEqual(3, state.Projectiles.Count);
            Assert.AreEqual(BotAbilityPhase.Relocate, boss.Ability.Phase);
        }

        [Test]
        public void Snipe_WarnsThenFiresOnceAndLeaves()
        {
            var state = CreateFight(new BotTypeConfig("TestSniper", "BotShell", Rifle, engageRange: 16f,
                accuracy: 1f, behaviors: BotBehaviorFlags.Snipe), out var boss);

            Run(state, 1f);
            Assert.AreEqual(BotAbilityPhase.Aim, boss.Ability.Phase);
            Assert.AreEqual(BotTelegraph.AimLine, boss.Ability.Telegraph);
            Assert.AreEqual(0, state.Projectiles.Count);

            Run(state, 0.6f);
            Assert.AreEqual(1, state.Projectiles.Count);
            Assert.AreEqual(BotAbilityPhase.Relocate, boss.Ability.Phase);
        }

        // How far to the side of the player the shot passes. The player walks sideways the whole aim.
        float SnipeWalkingPlayer(string typeId, bool stopAfterLock)
        {
            var state = CreateFight(new BotTypeConfig(typeId, "BotShell", Rifle, engageRange: 16f,
                accuracy: 1f, behaviors: BotBehaviorFlags.Snipe), out var boss);
            var player = state.PlayerEntity;
            player.Position = new Vector3(-3f, 0f, 0f);
            player.Velocity = new Vector3(5f, 0f, 0f);

            for (int i = 0; i < 60 && state.Projectiles.Count == 0; i++)
            {
                bool locked = boss.Ability.Phase == BotAbilityPhase.Aim
                    && boss.Ability.PhaseEndTime - state.ElapsedTime < BotAbilityConfig.Default.SnipeLockTime;
                if (locked && stopAfterLock) player.Velocity = Vector3.zero;
                Notice(state, boss);
                Run(state, Step);
                if (state.Projectiles.Count == 0) player.Position += player.Velocity * Step;
            }
            Assert.AreEqual(1, state.Projectiles.Count);

            float flight = Vector3.Distance(boss.Position, player.Position) / boss.Weapon.Stats.ProjectileSpeed;
            var toPlayer = player.Position + player.Velocity * flight - boss.Position;
            return Vector3.Cross(boss.AimDirection, toPlayer).magnitude;
        }

        [Test]
        public void Snipe_HitsPlayerWhoKeepsWalking() =>
            Assert.Less(SnipeWalkingPlayer("TestSniperLead", stopAfterLock: false), 0.5f);

        [Test]
        public void Snipe_MissesPlayerWhoStopsAfterTheLock() =>
            Assert.Greater(SnipeWalkingPlayer("TestSniperJuke", stopAfterLock: true), 1f);

        [Test]
        public void Snipe_LostSight_CancelsTheShot()
        {
            var state = CreateFight(new BotTypeConfig("TestSniperLost", "BotShell", Rifle, engageRange: 16f,
                accuracy: 1f, behaviors: BotBehaviorFlags.Snipe), out var boss);

            Run(state, 0.2f);
            boss.Blackboard.CanSeeTarget = false;
            Run(state, 2f);

            Assert.AreEqual(0, state.Projectiles.Count);
            Assert.AreEqual(BotAbilityPhase.None, boss.Ability.Phase);
        }

        // At the very edge of the screen a rifleman walks in first, a sniper shoots from there.
        [TestCase(BotBehaviorFlags.Snipe, true)]
        [TestCase(BotBehaviorFlags.Shoot, false)]
        public void ScreenEdge_OnlySniperMayFight(BotBehaviorFlags behavior, bool allowed)
        {
            CreateFight(new BotTypeConfig("TestEdge", "BotShell", Rifle, behaviors: behavior), out var boss);
            var ctx = TestContextFactory.Create(combatViewport: new FakeCombatViewportAdapter
            {
                IsInsideHandler = (_, margin) => margin < 0.04f,
            });
            BotConstants.TryGetConfig(boss.TypeId, out var config);

            Assert.AreEqual(allowed, BotAbilityMoves.IsInView(boss.Position, false, in ctx, in config));
            Assert.AreEqual(allowed, BotAbilityMoves.IsInView(boss.Position, true, in ctx, in config));
        }

        [Test]
        public void Snipe_WatchesTheTargetWhileRunningToANewSpot()
        {
            var state = CreateFight(new BotTypeConfig("TestSniperWatch", "BotShell", Rifle, engageRange: 30f,
                accuracy: 1f, behaviors: BotBehaviorFlags.Snipe), out var boss);

            Run(state, 1.8f);

            Assert.AreEqual(BotAbilityPhase.Relocate, boss.Ability.Phase);
            var toPlayer = state.PlayerEntity.Position - boss.Position;
            Assert.Less(Vector3.Angle(boss.FacingDirection, toPlayer), 30f);
        }

        [Test]
        public void Barrage_FiresThenOverheatsWithoutFiring()
        {
            var state = CreateFight(new BotTypeConfig("TestGunner", "BotShell", Rifle, engageRange: 15f,
                magazineSize: 120, behaviors: BotBehaviorFlags.Barrage), out var boss);

            Run(state, 1f);
            Assert.AreEqual(0, state.Projectiles.Count, "Only the warning during the spin-up");

            Run(state, 5f);
            Assert.AreEqual(BotAbilityPhase.Vent, boss.Ability.Phase);
            int fired = state.Projectiles.Count;
            Assert.Greater(fired, 5);

            Run(state, 1f);
            Assert.AreEqual(fired, state.Projectiles.Count);
        }

        static BotTypeConfig SquadLeader(string id, BotBehaviorFlags behaviors, int followers = 2)
        {
            BotConstants.RegisterOrOverride(new BotTypeConfig(id + "Follower", "BotShell", Rifle, engageRange: 15f,
                behaviors: BotBehaviorFlags.Patrol | BotBehaviorFlags.Chase | BotBehaviorFlags.Shoot
                           | BotBehaviorFlags.Escort));
            return new BotTypeConfig(id, "BotShell", Rifle, behaviors: behaviors,
                escort: new[] { new EscortRule(id + "Follower", followers) });
        }

        RaidState CreateSquad(BotTypeConfig config, out BotEntityState boss)
        {
            var state = CreateFight(config, out boss);
            BotSpawnSystem.SpawnEscort(state, boss, _navMesh, new FakeRaidEvents());
            return state;
        }

        [Test]
        public void Squad_SharesTargetAndOpensWithGuard()
        {
            var state = CreateSquad(SquadLeader("TestCommander", BotBehaviorFlags.SquadOrders), out var boss);
            Assert.AreEqual(3, state.Bots.Count);

            Run(state, Step);

            Assert.AreEqual(2, boss.Ability.SquadAlive);
            Assert.AreEqual(SquadOrder.Guard, boss.Ability.Order);
            Assert.AreEqual(BotCue.OrderGuard, boss.Ability.Cue);
            Assert.IsTrue(state.Bots[1].Blackboard.HasTarget);
            Assert.IsFalse(state.Bots[1].Blackboard.CanSeeTarget, "A call-out is not sight");
        }

        [Test]
        public void Squad_OrdersChangeOverTime()
        {
            var state = CreateSquad(SquadLeader("TestCommanderOrders", BotBehaviorFlags.SquadOrders), out var boss);
            Run(state, Step);
            state.ElapsedTime = boss.Ability.NextOrderTime;
            Run(state, Step);

            Assert.AreNotEqual(SquadOrder.Guard, boss.Ability.Order);
        }

        [Test]
        public void Squad_EscortDead_LeaderEnrages()
        {
            var state = CreateSquad(SquadLeader("TestEnrage", BotBehaviorFlags.SquadOrders), out var boss);
            Run(state, Step);
            Assert.IsFalse(boss.Ability.Enraged);

            for (int i = 1; i < 3; i++) state.HealthMap[state.Bots[i].Id].IsAlive = false;
            Run(state, Step);

            Assert.IsTrue(boss.Ability.Enraged);
            Assert.AreEqual(BotAbilityConfig.Default.EnragedAggression, boss.Blackboard.Aggression, 0.01f);
        }

        [Test]
        public void Squad_GuardForgetsLostTarget()
        {
            var state = CreateSquad(SquadLeader("TestForget", BotBehaviorFlags.SquadOrders), out var boss);
            boss.Blackboard.ClearTarget();
            var guard = state.Bots[1];
            Notice(state, guard);
            guard.Blackboard.CanSeeTarget = false;
            guard.Blackboard.TimeSinceTargetSeen = 1000f;

            Run(state, Step);

            Assert.IsFalse(guard.Blackboard.HasTarget);
        }

        [Test]
        public void Snipe_DoesNotStartDuringMedkit()
        {
            var state = CreateFight(new BotTypeConfig("TestSniperHeal", "BotShell", Rifle, engageRange: 16f,
                behaviors: BotBehaviorFlags.Snipe | BotBehaviorFlags.Heal), out var boss);
            boss.Blackboard.HealCastEndTime = state.ElapsedTime + 1f;

            Run(state, 0.5f);

            Assert.AreEqual(BotAbilityPhase.None, boss.Ability.Phase);
        }

        [Test]
        public void Squad_LeaderDead_EscortIsReleased()
        {
            var state = CreateSquad(SquadLeader("TestRelease", BotBehaviorFlags.SquadOrders), out var boss);
            state.HealthMap[boss.Id].IsAlive = false;
            Run(state, Step);

            Assert.IsFalse(state.Bots[1].Ability.LeaderId.IsValid);
        }

        [Test]
        public void Squad_FriendlyFire_DoesNoDamage()
        {
            var state = CreateSquad(SquadLeader("TestFriendlyFire", BotBehaviorFlags.SquadOrders), out var boss);
            var projectile = ProjectileEntityState.Create(state.AllocateEId(), state.Bots[1].Id, Vector3.zero,
                Vector3.forward, 20f, state.ElapsedTime, 3f, 25f);
            state.Projectiles.Add(projectile);
            var ctx = TestContextFactory.Create();

            DamageSystem.Tick(state, new List<HitSignal>
            {
                new() { ProjectileId = projectile.Id, TargetId = boss.Id, Damage = 25f },
            }, in ctx);

            var health = state.HealthMap[boss.Id];
            Assert.AreEqual(health.MaxHp, health.CurrentHp);
            Assert.AreEqual(0, state.Projectiles.Count);
        }

        [Test]
        public void Rally_CallsReinforcementsOncePerThreshold()
        {
            var state = CreateSquad(SquadLeader("TestRally", BotBehaviorFlags.Rally), out var boss);
            Run(state, 2f);
            Assert.AreEqual(3, state.Bots.Count, "Healthy boss calls nobody");

            state.HealthMap[boss.Id].CurrentHp = state.HealthMap[boss.Id].MaxHp * 0.5f;
            Run(state, 4f);

            Assert.AreEqual(3 + BotAbilityConfig.Default.RallyCount, state.Bots.Count);
            Assert.AreEqual(boss.Id, state.Bots[state.Bots.Count - 1].Ability.LeaderId);
        }

        [Test]
        public void Medic_HealsLeaderUntilHit()
        {
            BotConstants.RegisterOrOverride(new BotTypeConfig("TestMedic", "BotShell", Rifle,
                behaviors: BotBehaviorFlags.Escort | BotBehaviorFlags.HealLeader));
            var state = CreateSquad(new BotTypeConfig("TestPatient", "BotShell", Rifle,
                behaviors: BotBehaviorFlags.None, escort: new[] { new EscortRule("TestMedic", 1) }), out var boss);
            var health = state.HealthMap[boss.Id];
            health.CurrentHp = 50f;

            Run(state, 1f);
            Assert.AreEqual(50f + BotAbilityConfig.Default.HealLeaderRate, health.CurrentHp, 0.5f);

            float before = health.CurrentHp;
            state.Bots[1].Blackboard.LastDamageTime = state.ElapsedTime;
            Run(state, 1f);
            Assert.AreEqual(before, health.CurrentHp, 0.01f);
        }
    }
}
