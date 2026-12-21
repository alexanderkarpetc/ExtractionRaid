using System.Collections.Generic;
using UnityEngine;

namespace State
{
    public enum ArenaTeam : byte { None, Blue, Red }

    public enum ArenaPhase : byte { Playing, Ended }

    /// <summary>One connected peer as shown on the scoreboard.</summary>
    public class ArenaPlayerState
    {
        public int PeerId;
        public string Name;
        public ArenaTeam Team;
        public int PlayerKills;
        public int BotKills;
        public int Deaths;
    }

    public struct ArenaKillEntry
    {
        public string Killer;
        public ArenaTeam KillerTeam;
        public string Victim;
        public ArenaTeam VictimTeam;
        public int Points;
        public float Time; // RaidState.ElapsedTime of this peer, for fading the feed
    }

    /// <summary>
    /// Team-fight arena. Null on <see cref="RaidState.Arena"/> outside the arena mode.
    /// The host owns score, phase and roster; clients hold a copy.
    /// See docs/ai/arena.md.
    /// </summary>
    public class ArenaState
    {
        public bool IsHost;
        public int LocalPeerId;
        public ArenaTeam LocalTeam;

        public ArenaPhase Phase;
        public int MatchIndex;
        public int TargetScore;
        public int BlueScore;
        public int RedScore;
        public ArenaTeam Winner;
        public float RestartAt; // ElapsedTime; meaningful while Phase == Ended

        public float RespawnAt; // ElapsedTime at which the local player may spawn

        // Host schedule
        public float NextBotSpawnAt;
        public float NextCrateSpawnAt;
        public readonly Dictionary<EId, float> CrateSpawnTimes = new();

        public readonly List<ArenaPlayerState> Players = new();
        public readonly List<ArenaKillEntry> KillFeed = new();

        // Every player entity spawned this session → its peer. Entries stay after death, so
        // a bullet or a bleed that lands after the shooter died still credits the shooter.
        public readonly Dictionary<EId, int> EntityPeers = new();

        // Last attacker of entities this peer owns. A bleed death carries no killer id.
        public readonly Dictionary<EId, EId> LastAttackers = new();
    }

    public struct RemoteMotionSample
    {
        public float Time; // local ElapsedTime at arrival
        public Vector3 Position;
        public Vector3 Velocity;
        public Vector3 Facing;
        public Vector3 Aim;
        public Vector3 RollDirection;
        public bool IsRolling;
        public bool IsSprinting;
    }

    /// <summary>
    /// Present on characters simulated by another peer. They live in RaidState.Bots so the
    /// existing views work unchanged; AI systems skip them.
    /// </summary>
    public class RemoteCharacterState
    {
        public int OwnerPeer;
        public bool IsPlayer;
        public bool IsSprinting;
        public readonly List<RemoteMotionSample> Samples = new();
    }
}
