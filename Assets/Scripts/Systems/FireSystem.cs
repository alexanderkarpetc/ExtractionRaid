using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    /// <summary>Burning puddles: everyone who stands in one is set on fire.</summary>
    public static class FireSystem
    {
        // Floors above and below the puddle are safe.
        const float MaxHeightDifference = 1.5f;
        const float GroundSearchRadius = 2.5f;

        public static void Ignite(RaidState state, EId ownerId, Vector3 burstPoint, GrenadeSpec spec,
            in RaidContext context)
        {
            // The bottle may break on a wall: the fuel still ends up on the floor.
            var ground = burstPoint;
            if (context.NavMesh != null
                && context.NavMesh.SamplePosition(burstPoint, GroundSearchRadius, out var floor))
                ground = floor;

            state.FireZones.Add(new FireZoneState
            {
                Id = state.AllocateEId(),
                OwnerId = ownerId,
                Position = ground,
                Radius = spec.Radius,
                EndTime = state.ElapsedTime + spec.FireTime,
            });
        }

        public static void Tick(RaidState state, in RaidContext context)
        {
            for (int i = state.FireZones.Count - 1; i >= 0; i--)
            {
                var zone = state.FireZones[i];
                if (state.ElapsedTime >= zone.EndTime)
                {
                    state.FireZones.RemoveAt(i);
                    continue;
                }

                if (state.PlayerEntity != null)
                    TryIgnite(state, zone, state.PlayerEntity.Id, state.PlayerEntity.Position, in context);
                for (int b = 0; b < state.Bots.Count; b++)
                    TryIgnite(state, zone, state.Bots[b].Id, state.Bots[b].Position, in context);
            }
        }

        static void TryIgnite(RaidState state, FireZoneState zone, EId id, Vector3 position, in RaidContext context)
        {
            if (!Contains(zone, position)) return;
            if (!state.HealthMap.TryGetValue(id, out var health) || !health.IsAlive) return;

            // Fire does not reach through a wall.
            if (context.Physics != null && context.Physics.Linecast(
                    zone.Position + Vector3.up * 0.5f, position + Vector3.up, BotConstants.VisionBlockingMask))
                return;

            StatusEffectSystem.ApplyTimed(state, id, StatusEffectType.Burning, zone.OwnerId,
                StatusEffectConstants.BurnTime, context.Events);
        }

        /// <summary>The way out of the fire this point is in. False when it is not burning there.</summary>
        public static bool TryGetEscape(RaidState state, Vector3 position, Vector3 fallback, out Vector3 direction)
        {
            direction = Vector3.zero;
            for (int i = 0; i < state.FireZones.Count; i++)
            {
                var zone = state.FireZones[i];
                if (!Contains(zone, position)) continue;

                var away = position - zone.Position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = fallback;
                direction = away.normalized;
                return true;
            }
            return false;
        }

        static bool Contains(FireZoneState zone, Vector3 position)
        {
            if (Mathf.Abs(position.y - zone.Position.y) > MaxHeightDifference) return false;
            float x = position.x - zone.Position.x, z = position.z - zone.Position.z;
            return x * x + z * z <= zone.Radius * zone.Radius;
        }
    }
}
