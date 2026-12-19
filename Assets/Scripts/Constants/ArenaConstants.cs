using UnityEngine;

namespace Constants
{
    /// <summary>Tuning for the team-fight arena (docs/ai/arena.md).</summary>
    public static class ArenaConstants
    {
        public const string LevelId = "arena";

        // Match
        public const int TargetScore = 100;
        public const int PlayerKillPoints = 10;
        public const int BotKillPoints = 1;
        public const float RestartDelay = 8f;
        public const float RespawnDelay = 4f;

        // Bots
        public const string PlayerTypeId = "ArenaPlayer";
        public const string ScavTypeId = "Scav";
        public const string PmcTypeId = "PMC";
        public const int MaxBots = 2;
        public const float BotSpawnInterval = 14f;
        public const float BotSpawnMinPlayerDistance = 14f;
        public const float PmcChance = 0.1f; // the rest are weak Scavs
        public const float BotCoolWeaponChance = 0.18f;
        // Bot senses. The arena is small and someone is always shooting, so raid values let
        // every bot see off-screen and home in on each gunshot across the map.
        public const float BotVisionRange = 16f;
        public const float BotGunshotHearingRange = 14f;
        public const float BotGunshotPosErrorFraction = 0.4f;

        // Crates
        public const string CrateTypeId = "ArenaCrate";
        public const int MaxCrates = 3;
        public const float FirstCrateDelay = 10f;
        public const float CrateSpawnInterval = 25f;
        public const float CrateLifetime = 120f;

        // Old drops are removed first once the map gets littered.
        public const int MaxCorpses = 12;
        public const int MaxGroundItems = 20;

        // Loadout
        public const int SpareMagazines = 6;
        public const int MinSpareAmmo = 30;

        // Rare and better guns drop to the ground when their owner dies.
        public const float RareWeight = 0.55f;
        public const float EpicWeight = 0.30f;
        public const float LegendaryWeight = 0.15f;

        // Network
        public const ushort DefaultPort = 7777;
        public const int EIdsPerPeer = 10_000_000;
        public const float MotionInterval = 0.05f;
        public const float VitalsInterval = 0.25f;
        public const float LootInterval = 0.2f;
        public const float MatchStateInterval = 1f;
        public const float InterpolationDelay = 0.12f;
        public const float MaxExtrapolation = 0.15f;
        public const float SnapDistance = 4f;
        public const int MotionBatch = 15; // keeps one unreliable packet under the MTU

        public static readonly Color BlueColor = new(0.30f, 0.60f, 1f);
        public static readonly Color RedColor = new(1f, 0.32f, 0.30f);
    }
}
