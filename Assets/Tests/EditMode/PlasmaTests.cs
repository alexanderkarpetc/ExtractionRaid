using System.Collections.Generic;
using NUnit.Framework;
using Session;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    public class PlasmaTests
    {
        RaidState state;
        RaidContext ctx;
        EId player, bot;
        HealthState hp;

        [SetUp]
        public void Setup()
        {
            int next = 0;
            state = RaidState.Create(() => new EId(++next));
            player = state.AllocateEId();
            bot = state.AllocateEId();
            state.PlayerEntity = PlayerEntityState.Create(player, Vector3.back * 8);
            state.Bots.Add(new BotEntityState { Id = bot, Position = Vector3.zero });
            state.HealthMap[player] = HealthState.Create(100);
            state.HealthMap[bot] = hp = HealthState.Create(100);
            ctx = TestContextFactory.Create(new FakeInputAdapter { AttackPressed = true, AttackJustPressed = true });
        }

        [TestCase(FiringPattern.Single, 1)]
        [TestCase(FiringPattern.Auto, 1)]
        [TestCase(FiringPattern.Scatter, 7)]
        [TestCase(FiringPattern.LeverAction, 1)]
        public void Fire_NoCharge_OneCellPerVolley(FiringPattern pattern, int count)
        {
            var payload = ScriptableObject.CreateInstance<PlasmaPayloadDefinition>();
            WeaponBuilderTestFactory.SetPrivateField(payload, "_archetype", "Plasma");
            var delivery = WeaponBuilderTestFactory.MakeDelivery(pattern: pattern);
            try
            {
                var gun = state.PlayerEntity.EquippedWeapon = new WeaponEntityState
                {
                    PayloadDefinition = payload, DeliveryDefinition = delivery,
                    Phase = WeaponPhase.Ready, AmmoType = "Ammo_EnergyCell", AmmoInMagazine = 3,
                    Stats = new WeaponStats { Damage = 6, ProjectileSpeed = 14, ProjectilesPerShot = count }
                };
                ShootingSystem.Tick(state, ctx);
                Assert.AreEqual(2, gun.AmmoInMagazine);
                Assert.AreEqual(count, state.Projectiles.Count);
                foreach (var shot in state.Projectiles)
                {
                    Assert.AreEqual(pattern, shot.Pattern);
                    Assert.AreEqual(PayloadArchetypeKey.Plasma, shot.Archetype);
                    Assert.AreEqual(shot.Position, shot.Origin);
                }
            }
            finally
            {
                Object.DestroyImmediate(payload);
                Object.DestroyImmediate(delivery);
            }
        }

        void Fire(FiringPattern pattern, bool wall = false, float distance = 8)
        {
            var shot = ProjectileEntityState.Create(state.AllocateEId(), player, Vector3.back * distance,
                Vector3.forward, 14, state.ElapsedTime, 3, 5, archetype: PayloadArchetypeKey.Plasma);
            shot.Pattern = pattern;
            state.Projectiles.Add(shot);
            if (wall)
                ProjectileSystem.ResolveCollision(state, new CollisionSignal { ProjectileId = shot.Id }, ctx);
            else
                DamageSystem.Tick(state, new List<HitSignal>
                {
                    new() { ProjectileId = shot.Id, TargetId = bot, Damage = shot.Damage }
                }, ctx);
            Assert.IsEmpty(state.Projectiles);
        }

        [Test]
        public void Single_DirectPlusSplash_SelfRiskAndCover()
        {
            state.PlayerEntity.Position = Vector3.right;
            Fire(FiringPattern.Single);
            Assert.AreEqual(100 - 5 - 5 * ctx.PlasmaConfig.SingleSplash, hp.CurrentHp, .001f);
            Assert.Less(state.HealthMap[player].CurrentHp, 100);
            float before = hp.CurrentHp;
            ctx = TestContextFactory.Create(physics: new FakePhysicsAdapter { Blocked = true });
            Fire(FiringPattern.Single, true);
            Assert.AreEqual(before, hp.CurrentHp);
        }

        [Test]
        public void Auto_DecaysOneStackThenBurstsOnFifth()
        {
            Fire(FiringPattern.Auto);
            Fire(FiringPattern.Auto);
            state.ElapsedTime = .9f;
            PlasmaSystem.Tick(state, ctx);
            Assert.AreEqual(1, state.PlasmaCharges[0].Hits);
            for (int i = 0; i < 3; i++) Fire(FiringPattern.Auto);
            Assert.AreEqual(4, state.PlasmaCharges[0].Hits);
            float before = hp.CurrentHp;
            Fire(FiringPattern.Auto);
            Assert.IsEmpty(state.PlasmaCharges);
            Assert.AreEqual(5 * (1 + ctx.PlasmaConfig.AutoSplash + ctx.PlasmaConfig.BurstDamage),
                before - hp.CurrentHp, .001f);
        }

        [Test]
        public void Scatter_OnlySurfaceBurns_ExpiresAfterFiveTicks()
        {
            Fire(FiringPattern.Scatter);
            Assert.Zero(state.PlasmaAreas[0].TickDamage);
            Fire(FiringPattern.Scatter, true);
            float before = hp.CurrentHp;
            state.ElapsedTime = 2;
            PlasmaSystem.Tick(state, ctx);
            Assert.AreEqual(5 * 5 * ctx.PlasmaConfig.PoolDamage, before - hp.CurrentHp, .001f);
            Assert.IsEmpty(state.PlasmaAreas);
        }

        [Test]
        public void Pool_KillCreditedOnce_EvenWithOverlappingAreas()
        {
            Fire(FiringPattern.Scatter, true);
            Fire(FiringPattern.Scatter, true);
            hp.CurrentHp = .25f;
            float damage = state.PlayerDamageDealt;
            state.ElapsedTime = .31f;
            PlasmaSystem.Tick(state, ctx);
            Assert.IsFalse(hp.IsAlive);
            Assert.AreEqual(1, state.PlayerKills);
            Assert.AreEqual(damage + .25f, state.PlayerDamageDealt, .001f);
        }

        [Test]
        public void Configuration_PreservesCoreAndMagazine()
        {
            var build = new WeaponConfiguration(new PayloadCoreInstance("Plasma", RarityTier.Rare),
                new DeliveryCoreInstance("Scatter", RarityTier.Common), null, 3);
            var json = JsonUtility.ToJson(Save.WeaponConfigSaveData.FromConfig(build));
            var restored = JsonUtility.FromJson<Save.WeaponConfigSaveData>(json).ToConfig();
            Assert.AreEqual("Plasma", restored.Payload.DefinitionId);
            Assert.AreEqual(RarityTier.Rare, restored.Payload.Rarity);
            Assert.AreEqual("Scatter", restored.Delivery.DefinitionId);
            Assert.AreEqual(3, restored.AmmoInMagazine);
        }

        [Test]
        public void Lever_GrowsAndCaps()
        {
            Fire(FiringPattern.LeverAction, true, 1);
            float near = 100 - hp.CurrentHp;
            Fire(FiringPattern.LeverAction, true, 15);
            float far = 100 - near - hp.CurrentHp;
            Assert.Greater(far, near);
            Assert.Greater(state.PlasmaAreas[1].Radius, state.PlasmaAreas[0].Radius);
            float before = hp.CurrentHp;
            Fire(FiringPattern.LeverAction, true, 30);
            Assert.AreEqual(far, before - hp.CurrentHp, .001f);
            Assert.AreEqual(state.PlasmaAreas[1].Radius, state.PlasmaAreas[2].Radius);
        }
    }
}
