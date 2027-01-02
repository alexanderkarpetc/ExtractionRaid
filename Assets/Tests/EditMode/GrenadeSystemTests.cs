using Adapters;
using Constants;
using NUnit.Framework;
using Session;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    public class GrenadeSystemTests
    {
        [Test]
        public void PlayerGrenade_CountsEnemyDamageButNotSelfDamage()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var player = state.AllocateEId();
            var enemy = state.AllocateEId();
            state.PlayerEntity = PlayerEntityState.Create(player, Vector3.zero);
            state.HealthMap[player] = HealthState.Create(100f);
            state.Bots.Add(BotEntityState.Create(enemy, "test", Vector3.zero, new Vector3[0]));
            state.HealthMap[enemy] = HealthState.Create(35f);
            state.Grenades.Add(GrenadeEntityState.Create(state.AllocateEId(), player, 0f, 1f, 80f, 5f));
            state.ElapsedTime = 2f;
            var context = new RaidContext(deltaTime: 0.01f, events: new FakeRaidEvents(),
                time: new FakeTimeAdapter(), input: new FakeInputAdapter(), navMesh: new FakeNavMeshAdapter(),
                grenadePositions: new FixedGrenadePositionAdapter(Vector3.zero));
            GrenadeSystem.TickExplosions(state, in context);
            Assert.AreEqual(35f, state.Stats.Damage);
            Assert.AreEqual(1, state.Stats.Kills);
        }

        [TestCase(true, 100f)]
        [TestCase(false, 20f)]
        public void TickExplosions_PlayerDamage_RespectsGodMode(bool godMode, float expectedHp)
        {
            int nextId = 10;
            var state = RaidState.Create(() => new EId(nextId++));
            state.ElapsedTime = 2f;

            var playerId = new EId(1);
            state.PlayerEntity = PlayerEntityState.Create(playerId, Vector3.zero);
            state.HealthMap[playerId] = HealthState.Create(100f);
            state.Grenades.Add(GrenadeEntityState.Create(
                new EId(2), new EId(3), spawnTime: 0f, fuseTime: 1f,
                damage: 80f, explosionRadius: 5f));

            var cheats = CheatsConfig.Default;
            cheats.GodMode = godMode;
            var events = new FakeRaidEvents();
            var context = new RaidContext(
                deltaTime: 1f / 60f,
                events: events,
                time: new FakeTimeAdapter(),
                input: new FakeInputAdapter(),
                navMesh: new FakeNavMeshAdapter(),
                grenadePositions: new FixedGrenadePositionAdapter(Vector3.zero),
                cheatsConfig: cheats);

            GrenadeSystem.TickExplosions(state, in context);

            Assert.AreEqual(expectedHp, state.HealthMap[playerId].CurrentHp, 0.001f);
            Assert.IsTrue(state.HealthMap[playerId].IsAlive);
            Assert.IsTrue(events.EntityDamagedCalled,
                "God Mode should preserve the normal feedback event pipeline.");
            Assert.IsTrue(events.GrenadeExplodedCalled);
            Assert.AreEqual(0, state.Grenades.Count);
        }

        [Test]
        public void TickExplosions_OcclusionUsesEnvironmentBlockingMask()
        {
            int nextId = 10;
            var state = RaidState.Create(() => new EId(nextId++));
            state.ElapsedTime = 2f;

            var playerId = new EId(1);
            state.PlayerEntity = PlayerEntityState.Create(playerId, Vector3.zero);
            state.HealthMap[playerId] = HealthState.Create(100f);
            state.Grenades.Add(GrenadeEntityState.Create(
                new EId(2), new EId(3), spawnTime: 0f, fuseTime: 1f,
                damage: 80f, explosionRadius: 5f));

            var physics = new FakePhysicsAdapter { Blocked = true };
            var context = new RaidContext(
                deltaTime: 1f / 60f,
                events: new FakeRaidEvents(),
                time: new FakeTimeAdapter(),
                input: new FakeInputAdapter(),
                physics: physics,
                navMesh: new FakeNavMeshAdapter(),
                grenadePositions: new FixedGrenadePositionAdapter(Vector3.zero));

            GrenadeSystem.TickExplosions(state, in context);

            Assert.AreEqual(BotConstants.VisionBlockingMask.value,
                physics.LastLinecastLayerMask);
            Assert.AreEqual(100f, state.HealthMap[playerId].CurrentHp);
        }

        // ── Types, fuse and throw ─────────────────────────────

        [Test]
        public void ThrowVelocity_LandsAtTheRequestedDistance([Values(3f, 10f, 18f)] float distance)
        {
            var start = GrenadeConstants.LaunchPoint(Vector3.zero, Vector3.forward);
            var velocity = GrenadeSystem.ComputeThrowVelocity(Vector3.forward, distance);

            float time = 0f;
            var position = start;
            while (position.y > 0f && time < 10f)
                position = GrenadeConstants.PositionAt(start, velocity, time += 0.001f);

            Assert.AreEqual(distance, position.z, 0.05f);
        }

        [Test]
        public void FragGrenade_ExplodesAShortTimeAfterTheFirstHit()
        {
            var state = StateWithBot(out _, out _);
            state.Grenades.Add(GrenadeEntityState.Create(state.AllocateEId(), EId.None, 0f, GrenadeCatalog.Frag));
            var positions = new FixedGrenadePositionAdapter(Vector3.zero);
            var events = new FakeRaidEvents();
            var context = Context(events, positions);

            state.ElapsedTime = 1f;
            GrenadeSystem.TickExplosions(state, in context);
            Assert.IsFalse(events.GrenadeExplodedCalled, "Still in flight.");

            positions.Impacted = true;
            GrenadeSystem.TickExplosions(state, in context);
            Assert.IsFalse(events.GrenadeExplodedCalled, "The fuse has just started.");

            state.ElapsedTime += GrenadeCatalog.Frag.ImpactFuse + 0.01f;
            GrenadeSystem.TickExplosions(state, in context);
            Assert.IsTrue(events.GrenadeExplodedCalled);
        }

        [Test]
        public void ImpactGrenade_ExplodesOnTheFirstHit()
        {
            var state = StateWithBot(out _, out var events);
            state.Grenades.Add(GrenadeEntityState.Create(state.AllocateEId(), EId.None, 0f, GrenadeCatalog.Impact));
            var positions = new FixedGrenadePositionAdapter(Vector3.zero);
            var context = Context(events, positions);

            state.ElapsedTime = 1f;
            GrenadeSystem.TickExplosions(state, in context);
            Assert.IsFalse(events.GrenadeExplodedCalled);

            positions.Impacted = true;
            GrenadeSystem.TickExplosions(state, in context);
            Assert.IsTrue(events.GrenadeExplodedCalled);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ShockGrenade_StunsForItsTime_BossesForLess(bool boss)
        {
            var state = StateWithBot(out var bot, out var events);
            if (boss) bot.Ability = new BotAbilityState { Phase = BotAbilityPhase.Barrage };
            Explode(state, GrenadeCatalog.Shock, events);

            Assert.IsTrue(StatusEffectSystem.IsStunned(state, bot.Id));
            if (boss) Assert.AreEqual(BotAbilityPhase.None, bot.Ability.Phase);

            var context = Context(events, null);
            state.ElapsedTime += GrenadeCatalog.Shock.BossStunTime + 0.05f;
            StatusEffectSystem.Tick(state, in context);
            Assert.AreEqual(!boss, StatusEffectSystem.IsStunned(state, bot.Id));

            state.ElapsedTime += GrenadeCatalog.Shock.StunTime;
            StatusEffectSystem.Tick(state, in context);
            Assert.IsFalse(StatusEffectSystem.IsStunned(state, bot.Id));
        }

        [Test]
        public void FireGrenade_LeavesAPuddleThatIgnitesAndGoesOut()
        {
            var state = StateWithBot(out var bot, out var events);
            Explode(state, GrenadeCatalog.Fire, events);
            Assert.AreEqual(1, state.FireZones.Count);

            var context = Context(events, null);
            FireSystem.Tick(state, in context);
            Assert.IsTrue(StatusEffectSystem.HasEffect(state, bot.Id, StatusEffectType.Burning));

            float before = state.HealthMap[bot.Id].CurrentHp;
            state.ElapsedTime += StatusEffectConstants.BurnTickInterval + 0.01f;
            StatusEffectSystem.Tick(state, in context);
            Assert.AreEqual(before - StatusEffectConstants.BurnDamagePerTick,
                state.HealthMap[bot.Id].CurrentHp, 0.001f);

            state.ElapsedTime += GrenadeCatalog.Fire.FireTime;
            FireSystem.Tick(state, in context);
            StatusEffectSystem.Tick(state, in context);
            Assert.AreEqual(0, state.FireZones.Count);
            Assert.IsFalse(StatusEffectSystem.HasEffect(state, bot.Id, StatusEffectType.Burning));
        }

        [Test]
        public void FireZone_DoesNotReachThroughWallsOrOtherFloors()
        {
            var state = StateWithBot(out var bot, out var events);
            state.FireZones.Add(new FireZoneState { Radius = 3f, EndTime = 10f });

            var blocked = Context(events, null, new FakePhysicsAdapter { Blocked = true });
            FireSystem.Tick(state, in blocked);
            Assert.IsFalse(StatusEffectSystem.HasEffect(state, bot.Id, StatusEffectType.Burning));

            bot.Position = Vector3.up * 3f;
            var open = Context(events, null);
            FireSystem.Tick(state, in open);
            Assert.IsFalse(StatusEffectSystem.HasEffect(state, bot.Id, StatusEffectType.Burning));
        }

        [Test]
        public void GrenadeKey_WalksThroughCarriedTypesThenPutsThemAway()
        {
            var state = StateWithPlayer(out var player);
            var inventory = Carrying(state, "Grenade_Fire", "Grenade");
            var input = new FakeInputAdapter { GrenadePressed = true };
            var context = Context(new FakeRaidEvents(), null, input: input);

            GrenadeSystem.Tick(state, inventory, in context);
            Assert.IsTrue(player.IsInGrenadeMode);
            Assert.AreEqual(GrenadeType.Frag, player.SelectedGrenade);

            GrenadeSystem.Tick(state, inventory, in context);
            Assert.AreEqual(GrenadeType.Fire, player.SelectedGrenade, "The shock grenade is not carried.");

            GrenadeSystem.Tick(state, inventory, in context);
            Assert.IsFalse(player.IsInGrenadeMode);
        }

        [Test]
        public void QuickSlot_ThrowsItsOwnType()
        {
            var state = StateWithPlayer(out var player);
            var inventory = Carrying(state, "Grenade", "Grenade_Shock");
            inventory.QuickSlotBindings[2] = 1;
            var events = new FakeRaidEvents();
            var input = new FakeInputAdapter { QuickSlotPressed = 2, AimWorldPoint = Vector3.forward * 8f };
            var context = Context(events, null, input: input);

            GrenadeSystem.Tick(state, inventory, in context);
            Assert.AreEqual(GrenadeType.Shock, player.SelectedGrenade);

            input.QuickSlotPressed = -1;
            input.AttackPressed = true;
            GrenadeSystem.Tick(state, inventory, in context);
            input.AttackPressed = false;
            input.AttackJustReleased = true;
            GrenadeSystem.Tick(state, inventory, in context);

            Assert.AreEqual(GrenadeType.Shock, events.GrenadeSpawnedType);
            Assert.AreEqual(GrenadeType.Shock, state.Grenades[0].Type);
            Assert.IsNull(inventory.Backpack[1]);
            Assert.IsNotNull(inventory.Backpack[0]);
        }

        [Test]
        public void StunnedPlayer_CannotMoveOrHoldAGrenade()
        {
            var state = StateWithPlayer(out var player);
            player.IsInGrenadeMode = true;
            player.Velocity = Vector3.forward;
            var events = new FakeRaidEvents();
            StatusEffectSystem.ApplyTimed(state, player.Id, StatusEffectType.Stunned, EId.None, 2f, events);
            var context = Context(events, null, input: new FakeInputAdapter { MoveInput = Vector2.up });

            MovementSystem.Tick(state, in context);
            GrenadeSystem.Tick(state, Carrying(state, "Grenade"), in context);

            Assert.AreEqual(Vector3.zero, player.Velocity);
            Assert.IsFalse(player.IsInGrenadeMode);
        }

        static RaidState StateWithBot(out BotEntityState bot, out FakeRaidEvents events)
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            bot = BotEntityState.Create(state.AllocateEId(), "test", Vector3.zero, new Vector3[0]);
            state.Bots.Add(bot);
            state.HealthMap[bot.Id] = HealthState.Create(200f);
            events = new FakeRaidEvents();
            return state;
        }

        static RaidState StateWithPlayer(out PlayerEntityState player)
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            player = PlayerEntityState.Create(state.AllocateEId(), Vector3.zero);
            state.PlayerEntity = player;
            state.HealthMap[player.Id] = HealthState.Create(100f);
            return state;
        }

        static InventoryState Carrying(RaidState state, params string[] items)
        {
            var inventory = new InventoryState();
            for (int i = 0; i < items.Length; i++)
                inventory.Backpack[i] = ItemState.Create(state.AllocateEId(), items[i]);
            return inventory;
        }

        static void Explode(RaidState state, GrenadeSpec spec, FakeRaidEvents events)
        {
            state.Grenades.Add(GrenadeEntityState.Create(state.AllocateEId(), EId.None, state.ElapsedTime, spec));
            state.ElapsedTime += spec.FuseTime + 0.01f;
            var context = Context(events, new FixedGrenadePositionAdapter(Vector3.zero));
            GrenadeSystem.TickExplosions(state, in context);
        }

        static RaidContext Context(IRaidEvents events, IGrenadePositionAdapter positions,
            IPhysicsAdapter physics = null, IInputAdapter input = null) =>
            new RaidContext(deltaTime: 0.01f, events: events, time: new FakeTimeAdapter(),
                input: input ?? new FakeInputAdapter(), physics: physics, navMesh: new FakeNavMeshAdapter(),
                grenadePositions: positions);

        sealed class FixedGrenadePositionAdapter : IGrenadePositionAdapter
        {
            readonly Vector3 _position;

            public FixedGrenadePositionAdapter(Vector3 position) => _position = position;

            public bool Impacted;

            public Vector3? GetPosition(EId id) => _position;
            public bool HasImpacted(EId id) => Impacted;
        }
    }
}
