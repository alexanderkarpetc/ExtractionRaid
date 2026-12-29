using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>
    /// Machine gunner: shows the cone, then pours fire while turning slowly, then overheats and
    /// stands helpless. The answer is to circle at close range or break sight, and hit it during the vent.
    /// </summary>
    public sealed class BarrageNode : IBTNode
    {
        const float SpinUpTurnRate = 180f;
        const float ClosestApproach = 4f;

        public string Name => "Barrage";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            var bb = bot.Blackboard;
            var tuning = config.Abilities;
            float now = state.ElapsedTime;

            if (ability.Phase == BotAbilityPhase.None)
            {
                if (now < ability.NextAbilityTime || !BotAbilityMoves.CanStartAttack(bot, in ctx, in config)
                    || BotAbilityMoves.IsReloading(bot)
                    || BotAbilityMoves.FlatDistance(bot.Position, bb.LastKnownTargetPos) > config.EngageRange)
                    return this.Traced(bot, BTStatus.Failure);
                ability.Enter(BotAbilityPhase.SpinUp, now, tuning.BarrageSpinUp);
                ability.Direction = BotAbilityMoves.FlatDirection(
                    bot.Position, bb.LastKnownTargetPos, bot.FacingDirection);
            }

            var toTarget = BotAbilityMoves.FlatDirection(bot.Position, bb.LastKnownTargetPos, ability.Direction);
            switch (ability.Phase)
            {
                case BotAbilityPhase.SpinUp:
                    ability.Direction = BotAbilityMoves.Turn(ability.Direction, toTarget, SpinUpTurnRate, ctx.DeltaTime);
                    ShowCone(bot, in config, Mathf.Clamp01((now - ability.PhaseStartTime) / tuning.BarrageSpinUp));
                    bb.DebugStatus = "Barrage (spin-up)";
                    if (now >= ability.PhaseEndTime)
                        ability.Enter(BotAbilityPhase.Barrage, now, tuning.BarrageTime);
                    break;

                case BotAbilityPhase.Barrage:
                    ability.Direction = BotAbilityMoves.Turn(ability.Direction, toTarget,
                        tuning.BarrageTurnRate, ctx.DeltaTime);
                    ShowCone(bot, in config, 1f);
                    bb.DebugStatus = "Barrage";
                    bb.EffectiveAccuracy = tuning.BarrageAccuracy;
                    bot.DesiredAimPoint = bot.Position + ability.Direction * 10f;
                    bot.WantsToFire = true;
                    if (BotAbilityMoves.FlatDistance(bot.Position, bb.LastKnownTargetPos) > ClosestApproach)
                        bot.DesiredVelocity = ability.Direction * tuning.BarrageWalkSpeed;

                    // Keeps suppressing a target that hid, but an empty magazine ends it early.
                    bool empty = bot.Weapon != null && bot.Weapon.Stats.MagazineSize > 0
                                 && bot.Weapon.AmmoInMagazine <= 0;
                    if (now >= ability.PhaseEndTime || empty || BotAbilityMoves.IsReloading(bot))
                    {
                        bot.WantsToFire = false;
                        ability.Enter(BotAbilityPhase.Vent, now, tuning.BarrageVentTime);
                        ability.ShowCue(BotCue.Overheated, now, tuning.BarrageVentTime);
                    }
                    break;

                case BotAbilityPhase.Vent:
                    bot.DesiredVelocity = Vector3.zero;
                    bot.DesiredFacing = ability.Direction;
                    bb.DebugStatus = "Barrage (overheated)";
                    if (now < ability.PhaseEndTime) break;
                    if (bot.Weapon != null)
                    {
                        // The vent is the reload.
                        bot.Weapon.AmmoInMagazine = bot.Weapon.Stats.MagazineSize;
                        bot.Weapon.Phase = WeaponPhase.Ready;
                    }
                    ability.Phase = BotAbilityPhase.None;
                    ability.NextAbilityTime = now + tuning.BarrageCooldown;
                    break;

                default:
                    return this.Traced(bot, BTStatus.Failure);
            }
            return this.Traced(bot, BTStatus.Running);
        }

        static void ShowCone(BotEntityState bot, in BotTypeConfig config, float progress)
        {
            var ability = bot.Ability;
            bot.DesiredFacing = ability.Direction;
            ability.Telegraph = BotTelegraph.FireCone;
            ability.TelegraphEnd = bot.Position + ability.Direction * config.EngageRange;
            ability.TelegraphProgress = progress;
            // Matches the accuracy spread in BotCombatSystem.
            ability.TelegraphHalfAngle = (1f - config.Abilities.BarrageAccuracy) * 10f;
        }
    }
}
