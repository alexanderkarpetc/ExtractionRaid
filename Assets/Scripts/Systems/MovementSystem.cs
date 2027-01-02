using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    public static class MovementSystem
    {
        public const float MoveSpeed = 5f;

        public static void Tick(RaidState state, in RaidContext context)
        {
            var player = state.PlayerEntity;
            if (player == null) return;

            if (StatusEffectSystem.IsStunned(state, player.Id))
            {
                player.Velocity = Vector3.zero;
                return;
            }

            if (player.IsRolling)
            {
                player.Velocity = player.RollDirection * DodgeConstants.Speed;
            }
            else
            {
                var input = context.Input;
                if (input == null) return;

                var moveInput = input.MoveInput;
                var moveDirection = new Vector3(moveInput.x, 0f, moveInput.y);

                if (moveDirection.sqrMagnitude > 1f)
                    moveDirection.Normalize();

                var move = context.MovementConfig;
                float sprintScale = player.IsSprinting ? context.StaminaConfig.SprintSpeedMultiplier : 1f;
                float adsMoveScale = Mathf.Lerp(1f, move.AdsMoveSpeedMultiplier, player.AdsBlend);
                state.ArmorMap.TryGetValue(player.Id, out var playerArmor);
                float armorScale = ArmorSystem.ComputeArmorSpeedMultiplier(playerArmor);
                player.Velocity = moveDirection * (MoveSpeed * move.MoveSpeedMultiplier * adsMoveScale * sprintScale * armorScale);
            }

            var candidatePos = player.Position + player.Velocity * context.DeltaTime;

            if (context.NavMesh != null &&
                context.NavMesh.SamplePosition(candidatePos, 1f, out var clampedPos))
            {
                player.Position = clampedPos;
            }
            else
            {
                player.Position = candidatePos;
            }
        }
    }
}
