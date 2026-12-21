using Constants;
using State;

namespace Systems
{
    /// <summary>Arena score, phases and team lookups. Only the host mutates the match.</summary>
    public static class ArenaMatchSystem
    {
        public static void StartMatch(ArenaState arena)
        {
            arena.MatchIndex++;
            arena.Phase = ArenaPhase.Playing;
            arena.TargetScore = ArenaConstants.TargetScore;
            arena.BlueScore = 0;
            arena.RedScore = 0;
            arena.Winner = ArenaTeam.None;
            foreach (var player in arena.Players)
            {
                player.PlayerKills = 0;
                player.BotKills = 0;
                player.Deaths = 0;
            }
        }

        /// <summary>Returns true when the finished match rolled over into a new one.</summary>
        public static bool TryRestart(ArenaState arena, float now)
        {
            if (arena.Phase != ArenaPhase.Ended || now < arena.RestartAt) return false;
            StartMatch(arena);
            return true;
        }

        /// <summary>
        /// 10 points for a player of the other team, 1 for a bot, nothing for bot kills,
        /// own team or kills after the final whistle.
        /// </summary>
        public static ArenaKillEntry RegisterKill(ArenaState arena, EId killerId, EId victimId,
            string botName, float now)
        {
            var killer = FindPlayer(arena, killerId);
            var victim = FindPlayer(arena, victimId);

            var entry = new ArenaKillEntry
            {
                Killer = killer?.Name ?? (killerId.IsValid ? "Bot" : ""),
                KillerTeam = killer?.Team ?? ArenaTeam.None,
                Victim = victim?.Name ?? botName ?? "Bot",
                VictimTeam = victim?.Team ?? ArenaTeam.None,
                Time = now,
            };

            if (arena.Phase != ArenaPhase.Playing) return entry;
            if (victim != null) victim.Deaths++;
            if (killer == null || killer.Team == ArenaTeam.None || killer == victim) return entry;
            if (victim != null && victim.Team == killer.Team) return entry;

            if (victim != null) killer.PlayerKills++;
            else killer.BotKills++;

            entry.Points = victim != null
                ? ArenaConstants.PlayerKillPoints
                : ArenaConstants.BotKillPoints;
            AddScore(arena, killer.Team, entry.Points, now);
            return entry;
        }

        static void AddScore(ArenaState arena, ArenaTeam team, int points, float now)
        {
            if (team == ArenaTeam.Blue) arena.BlueScore += points;
            else arena.RedScore += points;

            int score = team == ArenaTeam.Blue ? arena.BlueScore : arena.RedScore;
            if (score < arena.TargetScore) return;

            arena.Phase = ArenaPhase.Ended;
            arena.Winner = team;
            arena.RestartAt = now + ArenaConstants.RestartDelay;
        }

        public static ArenaPlayerState FindPlayer(ArenaState arena, EId entityId)
        {
            return arena.EntityPeers.TryGetValue(entityId, out int peer)
                ? FindPlayer(arena, peer)
                : null;
        }

        public static ArenaPlayerState FindPlayer(ArenaState arena, int peer)
        {
            foreach (var player in arena.Players)
                if (player.PeerId == peer) return player;
            return null;
        }

        /// <summary>Teammates do not hurt each other, and neither do bots.</summary>
        public static bool IsFriendlyFire(ArenaState arena, EId shooterId, EId targetId)
        {
            bool shooterIsPlayer = arena.EntityPeers.ContainsKey(shooterId);
            bool targetIsPlayer = arena.EntityPeers.ContainsKey(targetId);
            if (shooterIsPlayer != targetIsPlayer) return false;
            if (!shooterIsPlayer) return true;

            var shooter = FindPlayer(arena, shooterId);
            var target = FindPlayer(arena, targetId);
            return shooter != null && target != null && shooter.Team == target.Team;
        }

        public static bool HasFighters(ArenaState arena)
        {
            foreach (var player in arena.Players)
                if (player.Team != ArenaTeam.None) return true;
            return false;
        }
    }
}
