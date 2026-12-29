using System.Collections.Generic;
using Constants;
using Systems.Bot.BT;
using Systems.Bot.Nodes;
using UnityEngine;

namespace Systems.Bot
{
    public static class BotTreeBuilder
    {
        static readonly Dictionary<string, IBTNode> Cache = new();

        // Reset cache on every Play-mode enter — Domain Reload is disabled in this project
        // (ProjectSettings/EditorSettings.asset → m_EnterPlayModeOptions: 1), so static
        // dictionaries persist across sessions and would hand back BT trees built from stale
        // BotTypeConfig values after a behavior-flag edit. Hook here is cheap (Clear on
        // already-empty dict), keeps tests + Editor iteration deterministic.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCacheOnPlay() => Cache.Clear();

        public static IBTNode GetOrBuild(in BotTypeConfig config)
        {
            if (Cache.TryGetValue(config.TypeId, out var cached))
                return cached;

            var tree = Build(in config);
            Cache[config.TypeId] = tree;
            return tree;
        }

        static IBTNode Build(in BotTypeConfig config)
        {
            var branches = new List<IBTNode>();

            // FireForward — top-level, NOT gated by HasTarget. Stationary turrets fire continuously
            // in their current facing direction regardless of any perception state. Used by
            // FeedbackRange test bots. Placed first so other branches (if mixed) don't preempt.
            if (config.Has(BotBehaviorFlags.FireForward))
            {
                branches.Add(new FireForwardNode());
            }

            // Boss abilities own the bot from warning to recovery: healing, dodging or walking on
            // screen must not cut them short. They fail while idle.
            if (config.Has(BotBehaviorFlags.Rally)) branches.Add(new RallyNode());
            if (config.Has(BotBehaviorFlags.GrenadeVolley)) branches.Add(new GrenadeVolleyNode());
            if (config.Has(BotBehaviorFlags.Charge)) branches.Add(new ChargeNode());
            if (config.Has(BotBehaviorFlags.Barrage)) branches.Add(new BarrageNode());
            if (config.Has(BotBehaviorFlags.Snipe)) branches.Add(new SnipeNode());
            if (config.Has(BotBehaviorFlags.HealLeader)) branches.Add(new HealLeaderNode());

            if (config.Has(BotBehaviorFlags.Heal))
            {
                branches.Add(new HealNode());
            }

            if (config.Has(BotBehaviorFlags.Dodge))
            {
                // Cooldown lives inside DodgeNode (timestamp gate on NextDodgeTime).
                // A BTCooldown wrapper doesn't work here: it arms on Success, but the
                // node returns Running when the roll starts.
                branches.Add(new BTSequence("Dodge",
                    new BTCondition("Damaged?", (bot, _, _) => bot.Blackboard.WasDamaged || bot.IsRolling),
                    new DodgeNode()
                ));
            }

            if (config.Has(BotBehaviorFlags.Shoot) || config.Has(BotBehaviorFlags.Chase)
                || config.Has(BotBehaviorFlags.MeleeAttack) || config.Has(BotBehaviorFlags.Snipe))
            {
                var combatBranches = new List<IBTNode>();

                // Off-screen ranged bots must enter the real camera viewport before any
                // grenade, cover or shoot branch can own the tick.
                if (config.Has(BotBehaviorFlags.Shoot) || config.Has(BotBehaviorFlags.Snipe))
                    combatBranches.Add(new EnterEngagementViewNode());

                if (config.Has(BotBehaviorFlags.ThrowGrenade))
                {
                    combatBranches.Add(new BTCooldown("Grenade CD",
                        new ThrowGrenadeNode(),
                        config.GrenadeCooldown,
                        bb => bb.GrenadeCooldownTimer,
                        (bb, v) => bb.GrenadeCooldownTimer = v
                    ));
                }

                var engageBranch = new List<IBTNode>();

                // Melee comes first — when target is in contact range we want to
                // attack instead of chase past or shoot at point-blank.
                if (config.Has(BotBehaviorFlags.MeleeAttack))
                    engageBranch.Add(new BTCooldown("Melee CD",
                        new MeleeAttackNode(),
                        config.MeleeAttackCooldown,
                        bb => bb.MeleeAttackCooldownTimer,
                        (bb, v) => bb.MeleeAttackCooldownTimer = v
                    ));

                // Cover sits before Shoot: it returns Running while it owns movement
                // (seek / hide / peek / duck) and Failure when exposed at the peek
                // spot — falling through so ShootNode fires — or when no usable
                // cover exists, falling through to plain shoot/chase.
                if (config.Has(BotBehaviorFlags.TakeCover))
                    engageBranch.Add(new TakeCoverNode());

                if (config.Has(BotBehaviorFlags.Escort))
                    engageBranch.Add(new EscortNode());

                if (config.Has(BotBehaviorFlags.Snipe))
                    engageBranch.Add(new OverwatchNode());

                if (config.HasEscort && config.Abilities.KeepDistance > 0f && config.Has(BotBehaviorFlags.Shoot))
                    engageBranch.Add(new KeepDistanceNode());

                if (config.Has(BotBehaviorFlags.Shoot))
                    engageBranch.Add(new ShootNode());

                if (config.Has(BotBehaviorFlags.Chase))
                {
                    engageBranch.Add(new ChaseNode());
                    // Chase fails at the last-known-position when the target isn't
                    // visible — SearchNode takes over (scan around, then give up)
                    // instead of the old freeze-until-memory-expires statue.
                    engageBranch.Add(new SearchNode());
                }

                if (engageBranch.Count > 0)
                    combatBranches.Add(new BTSelector("Engage", engageBranch.ToArray()));

                // Alert? — reaction gate. Until the reaction window elapses the bot
                // hasn't "noticed" yet: no chasing, no shooting, no snap-to-target.
                branches.Add(new BTSequence("Combat",
                    new BTCondition("Alert?", (bot, _, _) => bot.Blackboard.HasTarget && bot.Blackboard.IsAlert),
                    new BTSelector("Tactics", combatBranches.ToArray())
                ));
            }

            if (config.Has(BotBehaviorFlags.Escort))
                branches.Add(new FollowLeaderNode());

            if (config.Has(BotBehaviorFlags.Patrol))
            {
                branches.Add(new PatrolNode());
            }

            return new BTSelector("Root", branches.ToArray());
        }
    }
}
