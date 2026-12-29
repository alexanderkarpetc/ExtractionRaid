using UnityEngine;

namespace State
{
    public class BotEntityState
    {
        public EId Id;
        public string TypeId;

        // Arena only: set on characters another peer simulates. AI systems skip these;
        // position and health arrive over the network.
        public RemoteCharacterState Remote;
        public bool IsRemote => Remote != null;
        public ArenaTeam Team;
        public string DisplayName;

        // Spatial
        public Vector3 Position;
        public Vector3 Velocity;
        public Vector3 FacingDirection;
        public Vector3 AimDirection;

        // Weapon
        public WeaponEntityState Weapon;

        // AI working memory
        public BotBlackboard Blackboard;

        // Boss abilities and escort duty; null on regular bots
        public BotAbilityState Ability;

        // Roll
        public bool IsRolling;
        public Vector3 RollDirection;
        public float RollStartTime;
        public float RollCooldownEndTime;

        // Visibility
        public bool IsVisibleToPlayer = true;
        // Smooth 0..1 version for the view fade at the FoV boundary (1 = fully visible, 0 = gone).
        // PlayerFOVSystem ramps it in a band near the cone/range edge; BotView drives the char
        // shader's screen-door dissolve. IsVisibleToPlayer stays the hard bool for gameplay.
        public float VisibilityFactor = 1f;

        // Too far from the player to matter: AI systems skip the bot and its view is inactive.
        // Written by BotDormancySystem.
        public bool IsDormant;

        // Stagger (hit reaction). EndTime у scaled Time.time. Bot can't fire while staggered.
        // Applied by DamageSystem on damage tick; consumed by BotShootingSystem (fire lockout)
        // and FlinchPresenter (visual spine lean).
        public float StaggerEndTime;

        // Intents (written by BT, consumed by movement/combat systems)
        public Vector3 DesiredVelocity;
        public Vector3 DesiredAimPoint;
        public bool WantsToFire;
        public bool WantsToDodge;
        public bool WantsToHeal;
        public bool WantsToThrowGrenade;
        public bool WantsToMeleeAttack;
        public Vector3 GrenadeThrowTarget;
        public bool WantsToHealLeader;
        public Vector3 DesiredFacing;   // zero = face the target or the way it walks
        public float SpeedLimit;        // 0 = the type's chase speed

        public static BotEntityState Create(EId id, string typeId, Vector3 position, Vector3[] patrolWaypoints)
        {
            return new BotEntityState
            {
                Id = id,
                TypeId = typeId,
                Position = position,
                Velocity = Vector3.zero,
                FacingDirection = Vector3.forward,
                AimDirection = Vector3.forward,
                Blackboard = new BotBlackboard { PatrolWaypoints = patrolWaypoints },
                DesiredVelocity = Vector3.zero,
                DesiredAimPoint = Vector3.zero,
                WantsToFire = false,
                WantsToDodge = false,
                WantsToHeal = false,
            };
        }

        public void ClearIntents()
        {
            DesiredVelocity = Vector3.zero;
            DesiredAimPoint = Vector3.zero;
            WantsToFire = false;
            WantsToDodge = false;
            WantsToHeal = false;
            WantsToThrowGrenade = false;
            WantsToMeleeAttack = false;
            GrenadeThrowTarget = Vector3.zero;
            WantsToHealLeader = false;
            DesiredFacing = Vector3.zero;
            SpeedLimit = 0f;
            if (Ability != null) Ability.Telegraph = BotTelegraph.None;
        }
    }
}
