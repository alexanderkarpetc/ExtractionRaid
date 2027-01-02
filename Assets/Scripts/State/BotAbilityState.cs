using UnityEngine;

namespace State
{
    /// <summary>What a boss ability is doing right now. One ability runs at a time.</summary>
    public enum BotAbilityPhase : byte
    {
        None,
        Aim,        // sniper: laser on the target, the shot comes at the end
        Relocate,   // sniper: running to the next firing spot
        Windup,     // dash: a short crouch before the run
        Charge,     // dash: running up to the target
        SpinUp,     // machine gunner: cone is shown, no fire yet
        Barrage,    // machine gunner: sustained fire with a slow turn
        Vent,       // machine gunner: overheated, defenceless
        Volley,     // throwing a series of grenades
        Rally,      // calling reinforcements
    }

    /// <summary>What the squad of a boss does. The boss changes it, its escort reads it.</summary>
    public enum SquadOrder : byte
    {
        Assault,    // everyone fights on their own
        Guard,      // stand between the boss and the target
        Flank,      // go around the target from the sides
    }

    /// <summary>Ground marking that warns the player. Written every tick, drawn by the view.</summary>
    public enum BotTelegraph : byte
    {
        None,
        AimLine,
        FireCone,
        HealBeam,
    }

    /// <summary>Short callout above the head, so orders and openings can be read.</summary>
    public enum BotCue : byte
    {
        None,
        Rally,
        OrderAssault,
        OrderGuard,
        OrderFlank,
        Enraged,
        Overheated,
    }

    /// <summary>Working memory of boss abilities and escort duty. Null on regular bots.</summary>
    public class BotAbilityState
    {
        // Escort: whom this bot follows, and its place in the formation.
        public EId LeaderId;
        public int SquadSlot;
        public bool FlankDone;      // reached the flank and saw nobody: hunts alone until the next order

        // Leader
        public SquadOrder Order;
        public float NextOrderTime;
        public int SquadAlive;
        public bool HadSquad;
        public bool Enraged;
        public int RalliesDone;

        // Running ability
        public BotAbilityPhase Phase;
        public float PhaseStartTime;
        public float PhaseEndTime;
        public float NextAbilityTime;
        public float NextVolleyTime;
        public float NextPanicTime;
        public Vector3 Direction;   // locked or slowly turning aim
        public Vector3 Point;       // the spot to run to
        public int ShotsLeft;       // sniper: shots left in the series
        public int VolleyLeft;
        public float NextThrowTime;

        // NavMesh path of the running move
        public Vector3[] PathCorners;
        public int PathCornerCount;
        public int PathCornerIndex;
        public float PathRefreshTime;
        public Vector3 PathTarget;

        // Presentation
        public BotTelegraph Telegraph;
        public Vector3 TelegraphEnd;
        public float TelegraphProgress; // 0..1, 1 = about to happen
        public float TelegraphHalfAngle;
        public BotCue Cue;
        public float CueEndTime;

        public void Enter(BotAbilityPhase phase, float now, float duration)
        {
            Phase = phase;
            PhaseStartTime = now;
            PhaseEndTime = now + duration;
            PathCornerCount = 0;
        }

        /// <summary>A stun breaks an attack. Resting phases and the rally run on.</summary>
        public void Interrupt()
        {
            if (Phase == BotAbilityPhase.Vent || Phase == BotAbilityPhase.Rally) return;
            Phase = BotAbilityPhase.None;
            Telegraph = BotTelegraph.None;
        }

        public void ShowCue(BotCue cue, float now, float duration)
        {
            Cue = cue;
            CueEndTime = now + duration;
        }
    }
}
