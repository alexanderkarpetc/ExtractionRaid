using UnityEngine;

namespace State
{
    public class ProjectileEntityState
    {
        public EId Id;
        public EId OwnerId;
        public Vector3 Position;
        public Vector3 Direction;
        public float Speed;
        public float SpawnTime;
        public float Lifetime;
        public float Damage;
        public float ImpactImpulse;
        public float HeadshotDamageMultiplier;
        public float Penetration;
        public float ArmorDamage;
        public float BleedChance;
        public EId TargetedEntityId; // EId of the character the player aimed at (convergence), default = not targeted
        public PayloadArchetypeKey Archetype; // A2 — drives per-payload impact VFX dispatch.
        public Vector3 Origin;
        public FiringPattern Pattern;
        public int PierceRemaining;           // characters this shot still passes through (laser pistol overdrive)
        public EId LastPiercedId;             // the last character pierced; its repeat hits are ignored

        public static ProjectileEntityState Create(
            EId id, EId ownerId, Vector3 position, Vector3 direction,
            float speed, float spawnTime, float lifetime,
            float damage, float headshotDamageMultiplier = 1f, EId targetedEntityId = default,
            float penetration = 0f, float armorDamage = 0f, float bleedChance = 0f,
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic, float impactImpulse = 0f)
        {
            return new ProjectileEntityState
            {
                Id = id,
                OwnerId = ownerId,
                Position = position,
                Origin = position,
                Direction = direction,
                Speed = speed,
                SpawnTime = spawnTime,
                Lifetime = lifetime,
                Damage = damage,
                ImpactImpulse = impactImpulse,
                HeadshotDamageMultiplier = headshotDamageMultiplier,
                Penetration = penetration,
                ArmorDamage = armorDamage,
                BleedChance = bleedChance,
                TargetedEntityId = targetedEntityId,
                Archetype = archetype,
            };
        }
    }
}
