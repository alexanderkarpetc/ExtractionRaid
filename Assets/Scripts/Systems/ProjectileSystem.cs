using Session;
using State;

namespace Systems
{
    public static class ProjectileSystem
    {
        static void ResetIfIdle(RaidState state, in RaidContext context)
        {
            if (state.RangeLastHitTime < 0f ||
                state.ElapsedTime < state.RangeLastHitTime + context.ShootingConfig.RangeResetSeconds) return;

            state.RangeLastHitTime = -1f;
            state.RangeFirstHitTime = state.RangeDamage = state.RangeDps = 0f;
        }

        static void RecordRangeHit(RaidState state, float damage, in RaidContext context)
        {
            ResetIfIdle(state, in context);
            if (state.RangeLastHitTime < 0f) state.RangeFirstHitTime = state.ElapsedTime;
            state.RangeLastHitTime = state.ElapsedTime;
            state.RangeDamage += damage;
            // Keep short bursts readable and freeze the result between target hits.
            state.RangeDps = state.RangeDamage /
                System.Math.Max(1f, state.RangeLastHitTime - state.RangeFirstHitTime);
        }

        public static void ResolveCollision(RaidState state, in CollisionSignal collision, in RaidContext context)
        {
            for (int i = state.Projectiles.Count - 1; i >= 0; i--)
            {
                var projectile = state.Projectiles[i];
                if (projectile.Id != collision.ProjectileId) continue;

                if (collision.IsRangeTarget && projectile.OwnerId.IsValid &&
                    state.PlayerEntity != null && projectile.OwnerId == state.PlayerEntity.Id &&
                    projectile.Damage > 0f && !float.IsInfinity(projectile.Damage))
                {
                    RecordRangeHit(state, projectile.Damage, in context);
                }

                if (projectile.Archetype == PayloadArchetypeKey.Plasma)
                    PlasmaSystem.Impact(state, projectile, collision.Position + collision.Normal * 0.04f, EId.None, in context);

                float magnitude = projectile.ImpactImpulse;
                var impulse = magnitude > 0f && !float.IsInfinity(magnitude)
                    ? projectile.Direction.normalized * magnitude
                    : UnityEngine.Vector3.zero;
                context.Events.ProjectileHit(projectile.Id, collision.Position, collision.Normal,
                    collision.SurfaceType ?? "surface", projectile.Archetype, impulse, collision.AudioSurface);
                context.Events.ProjectileDespawned(projectile.Id);
                state.Projectiles.RemoveAt(i);
                return;
            }
        }

        public static void Tick(RaidState state, in RaidContext context)
        {
            ResetIfIdle(state, in context);
            for (int i = state.Projectiles.Count - 1; i >= 0; i--)
            {
                var proj = state.Projectiles[i];

                proj.Position += proj.Direction * (proj.Speed * context.DeltaTime);

                if (state.ElapsedTime - proj.SpawnTime >= proj.Lifetime)
                {
                    context.Events.ProjectileDespawned(proj.Id);
                    state.Projectiles.RemoveAt(i);
                }
            }
        }
    }
}
