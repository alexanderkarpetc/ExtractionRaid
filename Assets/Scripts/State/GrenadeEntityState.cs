using Constants;

namespace State
{
    public enum GrenadeType : byte
    {
        Frag,
        Shock,
        Fire,
        Impact,
    }

    public class GrenadeEntityState
    {
        public EId Id;
        public EId OwnerId;
        public GrenadeType Type;
        public float SpawnTime;
        public float FuseTime;
        public float Damage;
        public float ExplosionRadius;
        public float ImpactTime = -1f; // first hit on the world, -1 = still in flight

        public static GrenadeEntityState Create(
            EId id, EId ownerId,
            float spawnTime, float fuseTime, float damage, float explosionRadius,
            GrenadeType type = GrenadeType.Frag)
        {
            return new GrenadeEntityState
            {
                Id = id,
                OwnerId = ownerId,
                Type = type,
                SpawnTime = spawnTime,
                FuseTime = fuseTime,
                Damage = damage,
                ExplosionRadius = explosionRadius,
            };
        }

        public static GrenadeEntityState Create(EId id, EId ownerId, float spawnTime, GrenadeSpec spec) =>
            Create(id, ownerId, spawnTime, spec.FuseTime, spec.Damage, spec.Radius, spec.Type);
    }
}
