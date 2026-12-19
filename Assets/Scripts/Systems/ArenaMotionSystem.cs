using System.Collections.Generic;
using Constants;
using State;
using UnityEngine;

namespace Systems
{
    /// <summary>
    /// Replays remote characters slightly in the past, between two received samples, so they
    /// move smoothly at any frame rate.
    /// </summary>
    public static class ArenaMotionSystem
    {
        public static void Tick(RaidState state)
        {
            float renderTime = state.ElapsedTime - ArenaConstants.InterpolationDelay;
            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (!bot.IsRemote || !TryEvaluate(bot.Remote.Samples, renderTime, out var sample)) continue;

                bot.Position = sample.Position;
                bot.Velocity = sample.Velocity;
                bot.FacingDirection = sample.Facing;
                bot.AimDirection = sample.Aim;
                bot.IsRolling = sample.IsRolling;
                bot.RollDirection = sample.RollDirection;
                bot.Remote.IsSprinting = sample.IsSprinting;
            }
        }

        /// <summary>Also drops samples that can no longer be needed.</summary>
        public static bool TryEvaluate(List<RemoteMotionSample> samples, float time,
            out RemoteMotionSample result)
        {
            result = default;
            if (samples.Count == 0) return false;

            while (samples.Count > 1 && samples[1].Time <= time)
                samples.RemoveAt(0);

            var from = samples[0];
            result = from;
            if (time <= from.Time) return true;

            if (samples.Count == 1)
            {
                // Packets are late: coast briefly, then stand still.
                float ahead = Mathf.Min(time - from.Time, ArenaConstants.MaxExtrapolation);
                result.Position = from.Position + from.Velocity * ahead;
                return true;
            }

            var to = samples[1];
            if ((to.Position - from.Position).sqrMagnitude
                > ArenaConstants.SnapDistance * ArenaConstants.SnapDistance)
            {
                result = to;
                return true;
            }

            float t = Mathf.InverseLerp(from.Time, to.Time, time);
            result.Position = Vector3.Lerp(from.Position, to.Position, t);
            result.Velocity = Vector3.Lerp(from.Velocity, to.Velocity, t);
            result.Facing = Vector3.Slerp(from.Facing, to.Facing, t);
            result.Aim = Vector3.Slerp(from.Aim, to.Aim, t);
            return true;
        }
    }
}
