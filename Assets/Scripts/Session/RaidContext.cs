using Adapters;
using State;
using UnityEngine;

namespace Session
{
    public struct AimConfig
    {
        public bool AimSplitEnabled;
        public float AimFollowMultiplier;
        public float AdsAimFollowMultiplier;
        public float RecoilRecoveryMultiplier;
        public float AdsRecoilRecoveryMultiplier;
        public float MinAimDistance;
        // Sniper scope — while scoped, the aim is a damped spring chasing the cursor so it has
        // weight: low ergo = soft + underdamped (laggy, overshoots + bounces on stop); high ergo
        // = stiff + critically damped (snaps, no bounce). Stiffness = reach speed; Damping = ζ
        // ratio (below 1 → overshoot). Ends are lerped by the weapon's 0..1 ergonomics, shaped by
        // ScopeErgoImpact (curve exponent; 1 = linear, >1 = only high ergo feels tight).
        public float ScopeSpringStiffnessLow;
        public float ScopeSpringStiffnessHigh;
        public float ScopeSpringDampingLow;
        public float ScopeSpringDampingHigh;
        public float ScopeErgoImpact;
        // Aim-distance blend window (meters, XZ): cursor within Near → no scope; past Far → full.
        public float ScopeNearDistance;
        public float ScopeFarDistance;

        public static AimConfig Default => new AimConfig
        {
            AimSplitEnabled = true,
            AimFollowMultiplier = 1f,
            AdsAimFollowMultiplier = 1.5f,
            RecoilRecoveryMultiplier = 1f,
            AdsRecoilRecoveryMultiplier = 1.5f,
            MinAimDistance = 1.5f,
            ScopeSpringStiffnessLow = 120f,
            ScopeSpringStiffnessHigh = 900f,
            ScopeSpringDampingLow = 0.45f,
            ScopeSpringDampingHigh = 1f,
            ScopeErgoImpact = 1f,
            ScopeNearDistance = 4f,
            ScopeFarDistance = 13f,
        };
    }

    public struct ShootingConfig
    {
        public float RangeResetSeconds;
        public float ProjectileSpawnHeight;
        public bool ParallaxCorrection;
        public float ConvergenceBlend;
        public bool ConvergenceAimUp;
        public float AimUpHeightRatio;
        public float ProjectileSpeedMultiplier;
        public float DamageMultiplier;
        public bool NoRecoil;
        public float RecoilMultiplier;
        public float AdsRecoilMultiplier;
        public float RecoilForwardMultiplier;
        public float RecoilSideMultiplier;
        public bool InfiniteAmmo;
        public bool MuzzleBlockEnabled;
        public float MuzzleBlockBackoff;

        public static ShootingConfig Default => new ShootingConfig
        {
            RangeResetSeconds = 1f,
            ProjectileSpawnHeight = 0.3f,
            ParallaxCorrection = true,
            ConvergenceBlend = 0.3f,
            ConvergenceAimUp = true,
            AimUpHeightRatio = 0.85f,
            ProjectileSpeedMultiplier = 1f,
            DamageMultiplier = 1f,
            NoRecoil = false,
            RecoilMultiplier = 0.5f,
            AdsRecoilMultiplier = 0.6f,
            RecoilForwardMultiplier = 1f,
            RecoilSideMultiplier = 1f,
            InfiniteAmmo = false,
            MuzzleBlockEnabled = true,
            MuzzleBlockBackoff = 0.1f,
        };
    }

    public struct StaminaConfig
    {
        public float MaxStamina;
        public float SprintDrainRate;
        public float RegenRate;
        public float RegenDelay;
        public float SprintSpeedMultiplier;
        // Exhaustion hysteresis: once stamina empties, sprint is locked until stamina
        // recovers to this fraction of max. 0.10 = unlock at 10%.
        public float ExhaustionRecoveryRatio;

        public static StaminaConfig Default => new StaminaConfig
        {
            MaxStamina            = Constants.StaminaConstants.MaxStamina,
            SprintDrainRate       = Constants.StaminaConstants.SprintDrainRate,
            RegenRate             = Constants.StaminaConstants.RegenRate,
            RegenDelay            = Constants.StaminaConstants.RegenDelay,
            SprintSpeedMultiplier = Constants.StaminaConstants.SprintSpeedMultiplier,
            ExhaustionRecoveryRatio = 0.10f,
        };
    }

    public struct StaggerConfig
    {
        public bool  Enabled;
        public float DurationLight;
        public float DurationHeavy;
        public float DurationHeadshot;
        public float HeavyDamageThreshold;
        public bool  AIShootingLockout;

        public static StaggerConfig Default => new StaggerConfig
        {
            Enabled              = true,
            DurationLight        = 0.25f,
            DurationHeavy        = 0.5f,
            DurationHeadshot     = 0.6f,
            HeavyDamageThreshold = 0.3f,
            AIShootingLockout    = true,
        };
    }

    /// <summary>
    /// Raid clock. The countdown itself is derived — <c>RaidState.RaidDurationSeconds</c> minus
    /// <c>RaidState.ElapsedTime</c> — so nothing here is per-frame state. Warn/critical are HUD
    /// thresholds carried alongside the duration so the presenter reads one source.
    /// </summary>
    public struct RaidTimerConfig
    {
        /// <summary>Seconds before the raid ends in a KIA. 0 (or less) = no limit.</summary>
        public float DurationSeconds;
        public float WarnAtSeconds;
        public float CriticalAtSeconds;

        public static RaidTimerConfig Default => new RaidTimerConfig
        {
            DurationSeconds   = Constants.RaidTimerConstants.DefaultDurationSeconds,
            WarnAtSeconds     = Constants.RaidTimerConstants.DefaultWarnAtSeconds,
            CriticalAtSeconds = Constants.RaidTimerConstants.DefaultCriticalAtSeconds,
        };
    }

    public struct ArmorConfig
    {
        public bool  ForceNoArmor;
        public bool  ForceMaxArmor;
        public float DamageReductionK;
        public float RicochetChance;

        public static ArmorConfig Default => new ArmorConfig
        {
            ForceNoArmor     = false,
            ForceMaxArmor    = false,
            DamageReductionK = 30f,
            RicochetChance   = 0.4f,
        };
    }

    public struct FOVConfig
    {
        public bool  Enabled;
        public bool  ForceShowAllBots;
        public float NearRadius;
        public float FarRadius;
        public float Angle;
        public bool  OcclusionEnabled;

        public static FOVConfig Default => new FOVConfig
        {
            Enabled          = true,
            ForceShowAllBots = false,
            NearRadius       = 6f,
            FarRadius        = 25f,
            Angle            = 130f,
            OcclusionEnabled = true,
        };
    }

    public struct MovementConfig
    {
        public float MoveSpeedMultiplier;
        public float AdsMoveSpeedMultiplier;

        public static MovementConfig Default => new MovementConfig
        {
            MoveSpeedMultiplier    = 1f,
            AdsMoveSpeedMultiplier = 0.7f,
        };
    }

    /// <summary>
    /// Camera-space gate for ranged combat. Separate enter/exit margins provide hysteresis at
    /// the screen edge. Default is disabled so isolated tests opt in explicitly.
    /// </summary>
    public struct BotEngagementConfig
    {
        public bool  Enabled;
        public float ViewportEnterMargin;
        public float ViewportExitMargin;

        public static BotEngagementConfig Default => new BotEngagementConfig
        {
            Enabled = false,
            ViewportEnterMargin = 0.12f,
            ViewportExitMargin = 0.05f,
        };
    }

    /// <summary>
    /// Suspends idle bots far from the player. Separate sleep/wake distances provide hysteresis.
    /// Default is disabled so isolated tests opt in explicitly.
    /// </summary>
    public struct BotDormancyConfig
    {
        public bool  Enabled;
        public float SleepDistance;
        public float WakeDistance;

        public static BotDormancyConfig Default => new BotDormancyConfig
        {
            Enabled = false,
            SleepDistance = 70f,
            WakeDistance = 60f,
        };
    }

    /// <summary>
    /// Laser-archetype tunables. Two concerns:
    /// 1. Parabolic charge → damage curve (all lasers): <c>dmg = min + (1-min) × chargeRatio^power</c>.
    /// 2. Laser+Scatter signature mechanic: charge ratio modulates both spread cone and projectile
    ///    lifetime (range) — low charge = wide cone + short range, full charge = narrow cone + long range.
    /// </summary>
    public struct LaserConfig
    {
        public float ChargeTimeOverrideSeconds; // 0 = use payload asset value, >0 = override all rarities (delivery mult still applies)
        public float ChargeRatioPower;       // shape of linear-t → chargeRatio (default 1 = linear). >1 ease-in, <1 ease-out.
        public float ChargeDamageMin;        // 0 → multiplier at zero charge (default 0.1)
        public float ChargeDamagePower;      // curve exponent — 1 = linear, 2 = parabolic (default 2.0)
        public float ShotgunMinSpreadMult;   // multiplier on SpreadAngle at full charge (default 0.15)
        public float ShotgunMaxSpreadMult;   // multiplier on SpreadAngle at zero charge (default 1.5)
        public float ShotgunMinLifetimeMult; // multiplier on lifetime at zero charge (default 0.3)
        public float ShotgunMaxLifetimeMult; // multiplier on lifetime at full charge (default 1.5)
        // A4 — per-delivery charge time multipliers. Effective time = payload.ChargeTime × mult.
        public float SingleActionChargeMult; // Pistol — fast (default 0.6)
        public float AutoChargeMult;         // Rifle — baseline (default 1.0)
        public float ScatterChargeMult;      // Shotgun — slow (default 1.5)
        // Laser pistol: a tap is a usable shot, a full charge is an overdrive that pierces.
        public float PistolTapDamageMult;
        public float PistolChargedDamageMult;
        public float PistolOverdriveDamageMult;
        public int   PistolOverdrivePierce;

        /// <summary>Charge ratio at or above this counts as a full (overdrive) charge.</summary>
        public const float FullChargeRatio = 0.999f;

        public static LaserConfig Default => new LaserConfig
        {
            ChargeTimeOverrideSeconds = 0f,
            ChargeRatioPower          = 1f,
            ChargeDamageMin           = 0.1f,
            ChargeDamagePower      = 2f,
            ShotgunMinSpreadMult   = 0.15f,
            ShotgunMaxSpreadMult   = 1.5f,
            ShotgunMinLifetimeMult = 0.3f,
            ShotgunMaxLifetimeMult = 1.5f,
            SingleActionChargeMult = 0.6f,
            AutoChargeMult         = 1.0f,
            ScatterChargeMult      = 1.5f,
            PistolTapDamageMult       = 0.6f,
            PistolChargedDamageMult   = 1f,
            PistolOverdriveDamageMult = 2f,
            PistolOverdrivePierce     = 1,
        };

        /// <summary>Laser pistol damage multiplier: tap → charged ramp, then a jump at full charge.</summary>
        public float PistolDamageMultiplier(float chargeRatio)
        {
            float r = Mathf.Clamp01(chargeRatio);
            return r >= FullChargeRatio
                ? PistolOverdriveDamageMult
                : Mathf.Lerp(PistolTapDamageMult, PistolChargedDamageMult, r);
        }

        /// <summary>Characters a laser pistol shot passes through at this charge.</summary>
        public int PistolPierceCount(float chargeRatio) =>
            chargeRatio >= FullChargeRatio ? Mathf.Max(0, PistolOverdrivePierce) : 0;

        /// <summary>
        /// Map linear charge time t (elapsed / chargeTime, clamped to [0,1]) to curved chargeRatio
        /// via <c>ratio = t^ChargeRatioPower</c>. Default power=1 → identity (backward compat).
        /// Drives gameplay damage/burst/spread; CrosshairPresenter uses the section copy with same math.
        /// </summary>
        public float EvaluateChargeRatio(float linearT)
        {
            float t = Mathf.Clamp01(linearT);
            float power = Mathf.Max(0.01f, ChargeRatioPower);
            return Mathf.Pow(t, power);
        }

        /// <summary>Parabolic charge → damage multiplier. Computes once; safe for all archetypes (ballistic chargeRatio=1 → returns 1).</summary>
        public float ChargeDamageMultiplier(float chargeRatio)
        {
            float r = Mathf.Clamp01(chargeRatio);
            float curve = Mathf.Pow(r, ChargeDamagePower);
            return ChargeDamageMin + (1f - ChargeDamageMin) * curve;
        }

        /// <summary>Charge-time multiplier за delivery <see cref="FiringPattern"/>. Single/unknown → pistol.</summary>
        public float ChargeTimeMultiplierFor(FiringPattern pattern) => pattern switch
        {
            FiringPattern.Auto    => AutoChargeMult,
            FiringPattern.Scatter or FiringPattern.LeverAction => ScatterChargeMult,
            _                     => SingleActionChargeMult,
        };
    }

    /// <summary>
    /// Ballistic Rifle signature mechanic (B1). Sustained Ballistic+Auto fire grows weapon heat,
    /// heat multiplies spread (parabolic curve). Heat decays continuously via WeaponHeatSystem.
    /// Only Ballistic+Auto path increments — other archetypes have no contribution.
    /// </summary>
    public struct BarrelHeatConfig
    {
        public bool  Enabled;
        public int   MaxHeatShots;        // saturation point (shots to reach heat=1)
        public float DecayPerSecond;      // heat decay (1 → 0 over 1/decay seconds)
        public float HeatCurvePower;      // curve exponent for heat → spread mult
        public float MaxSpreadMultiplier; // spread multiplier at heat=1

        public static BarrelHeatConfig Default => new BarrelHeatConfig
        {
            Enabled             = false, // disabled у tests by default — opt-in
            MaxHeatShots        = 12,
            DecayPerSecond      = 0.5f,
            HeatCurvePower      = 1.8f,
            MaxSpreadMultiplier = 3f,
        };

        /// <summary>Effective spread multiplier за heat. <c>1 + curve × (max-1)</c>.</summary>
        public float SpreadMultiplier(float heatLevel)
        {
            float h = Mathf.Clamp01(heatLevel);
            float curve = Mathf.Pow(h, HeatCurvePower);
            return 1f + curve * (MaxSpreadMultiplier - 1f);
        }

        /// <summary>Heat increment per shot. <c>1/MaxHeatShots</c>.</summary>
        public float HeatPerShot => MaxHeatShots > 0 ? 1f / MaxHeatShots : 0f;
    }

    /// <summary>
    /// Dev/test cheats isolated through context — replaces direct <c>DevCheats.X</c> reads in systems.
    /// Per docs/ai/CLAUDE.md, systems must NOT read DevCheats directly; tunables flow through
    /// <c>RaidContext.*Config</c> structs. <c>RaidSession.Tick</c> copies from <c>DevCheats.Config.Cheats</c>
    /// into here when building the runtime context. Tests get <see cref="Default"/> (all cheats off)
    /// unless they explicitly inject a <c>CheatsConfig</c> via <c>TestContextFactory.Create</c>.
    /// Add new cheat toggles here as they appear (avoids touching System layer plumbing each time).
    /// </summary>
    public struct CheatsConfig
    {
        public bool GodMode;
        // Suppresses bleed apply + bleed tick damage on player victim. Orthogonal to GodMode:
        // GodMode lets bleed apply (icons show) but zeroes tick damage; IgnoreBleed is the
        // hard-off switch used to keep status row clean for isolated playtests.
        public bool IgnoreBleedOnPlayer;

        public static CheatsConfig Default => new CheatsConfig
        {
            GodMode = false,
            IgnoreBleedOnPlayer = false,
        };
    }

    /// <summary>
    /// Player-only character progression modifiers. Kept separate from DevCheats-backed configs
    /// so a player's skill tree never buffs bot shots that share the same raid context.
    /// </summary>
    public struct PlayerProgressionConfig
    {
        public float WeaponDamageMultiplier;
        public float PenetrationMultiplier;
        public float ArmorDamageMultiplier;
        public float HeadshotDamageMultiplier;
        public float RecoilMultiplier;
        public float RecoilRecoveryMultiplier;
        public float ReloadTimeMultiplier;
        public float EquipTimeMultiplier;
        public float HeatBuildupMultiplier;
        public float BleedAppliedMultiplier;

        public static PlayerProgressionConfig Default => new PlayerProgressionConfig
        {
            WeaponDamageMultiplier = 1f,
            PenetrationMultiplier = 1f,
            ArmorDamageMultiplier = 1f,
            HeadshotDamageMultiplier = 1f,
            RecoilMultiplier = 1f,
            RecoilRecoveryMultiplier = 1f,
            ReloadTimeMultiplier = 1f,
            EquipTimeMultiplier = 1f,
            HeatBuildupMultiplier = 1f,
            BleedAppliedMultiplier = 1f,
        };
    }

    public struct SlotConfig
    {
        public int Bet, Triple, Jackpot;
        public static SlotConfig Default => new SlotConfig { Bet = 10, Triple = 12, Jackpot = 30 };
    }

    public readonly struct RepairConfig
    {
        public readonly bool Available;
        public readonly int RatePercent, LossPercent, FloorPercent, LossSpread, TargetSpread;

        public RepairConfig(bool available, int ratePercent = 55, int lossPercent = 10, int floorPercent = 50,
            int lossSpread = 2, int targetSpread = 5)
        {
            Available = available;
            RatePercent = ratePercent;
            FloorPercent = floorPercent;
            LossPercent = lossPercent;
            LossSpread = lossSpread;
            TargetSpread = targetSpread;
        }
    }

    public readonly struct RaidContext
    {
        public readonly RepairConfig RepairConfig;
        public readonly SlotConfig SlotConfig;
        public readonly float DeltaTime;
        public readonly IRaidEvents Events;
        public readonly ITimeAdapter Time;
        public readonly IInputAdapter Input;
        public readonly INavMeshAdapter NavMesh;
        public readonly IPhysicsAdapter Physics;
        public readonly ICombatViewportAdapter CombatViewport;
        public readonly IGrenadePositionAdapter GrenadePositions;
        public readonly ICoreDefinitionRegistry CoreDefinitions;
        public readonly AimConfig AimConfig;
        public readonly ShootingConfig ShootingConfig;
        public readonly PlasmaConfig PlasmaConfig;
        public readonly StaminaConfig StaminaConfig;
        public readonly StaggerConfig StaggerConfig;
        public readonly ArmorConfig ArmorConfig;
        public readonly FOVConfig FOVConfig;
        public readonly MovementConfig MovementConfig;
        public readonly BotEngagementConfig BotEngagementConfig;
        public readonly BotDormancyConfig BotDormancyConfig;
        public readonly LaserConfig LaserConfig;
        public readonly BarrelHeatConfig BarrelHeatConfig;
        public readonly CheatsConfig CheatsConfig;
        public readonly RaidTimerConfig RaidTimerConfig;
        public readonly PlayerProgressionConfig PlayerProgressionConfig;

        public RaidContext(float deltaTime, IRaidEvents events, ITimeAdapter time,
            IInputAdapter input, INavMeshAdapter navMesh, IPhysicsAdapter physics = null,
            ICombatViewportAdapter combatViewport = null,
            IGrenadePositionAdapter grenadePositions = null,
            ICoreDefinitionRegistry coreDefinitions = null,
            AimConfig? aimConfig = null,
            ShootingConfig? shootingConfig = null,
            StaminaConfig? staminaConfig = null,
            StaggerConfig? staggerConfig = null,
            ArmorConfig? armorConfig = null,
            FOVConfig? fovConfig = null,
            MovementConfig? movementConfig = null,
            BotEngagementConfig? botEngagementConfig = null,
            LaserConfig? laserConfig = null,
            BarrelHeatConfig? barrelHeatConfig = null,
            CheatsConfig? cheatsConfig = null,
            RaidTimerConfig? raidTimerConfig = null,
            PlayerProgressionConfig? playerProgressionConfig = null,
            SlotConfig? slotConfig = null,
            BotDormancyConfig? botDormancyConfig = null,
            RepairConfig repairConfig = default,
            PlasmaConfig? plasmaConfig = null)
        {
            RepairConfig = repairConfig;
            SlotConfig = slotConfig ?? SlotConfig.Default;
            DeltaTime = deltaTime;
            Events = events;
            Time = time;
            Input = input;
            NavMesh = navMesh;
            Physics = physics;
            CombatViewport = combatViewport;
            GrenadePositions = grenadePositions;
            CoreDefinitions = coreDefinitions;
            AimConfig = aimConfig ?? AimConfig.Default;
            ShootingConfig = shootingConfig ?? ShootingConfig.Default;
            PlasmaConfig = plasmaConfig ?? PlasmaConfig.Default;
            StaminaConfig = staminaConfig ?? StaminaConfig.Default;
            StaggerConfig = staggerConfig ?? StaggerConfig.Default;
            ArmorConfig = armorConfig ?? ArmorConfig.Default;
            FOVConfig = fovConfig ?? FOVConfig.Default;
            MovementConfig = movementConfig ?? MovementConfig.Default;
            BotEngagementConfig = botEngagementConfig ?? BotEngagementConfig.Default;
            BotDormancyConfig = botDormancyConfig ?? BotDormancyConfig.Default;
            LaserConfig = laserConfig ?? LaserConfig.Default;
            BarrelHeatConfig = barrelHeatConfig ?? BarrelHeatConfig.Default;
            CheatsConfig = cheatsConfig ?? CheatsConfig.Default;
            RaidTimerConfig = raidTimerConfig ?? RaidTimerConfig.Default;
            PlayerProgressionConfig = playerProgressionConfig ?? PlayerProgressionConfig.Default;
        }
    }
}
