using System;
using Constants;
using UnityEngine;

namespace Quests
{
    public enum QuestTaskType
    {
        FindAndTransfer,
        KillEnemy,
        FindPlace,
        Extract,
        Craft,
        FindItem,
        SellItems,
        UpgradeBuilding,
        BuildWeapon,
    }

    /// <summary>
    /// Enemy categories selectable in quest tasks. Values map to
    /// <see cref="Constants.BotConstants"/> TypeIds via <see cref="EnemyTypeExtensions"/>.
    /// </summary>
    public enum EnemyType
    {
        Any = 0,
        Scav = 1,   // low-tier "Scav" — civilian/local scavenger
        PMC = 2,     // mid-tier human operator
        BossA = 3,
        BossAlleyCat = 4,
        BossLynx = 5,
        BossTiger = 6,
        BossJaguar = 7,
        BossHellcat = 8,
    }

    public static class EnemyTypeExtensions
    {
        /// <summary>
        /// Returns the BotTypeConfig TypeId string matching this enemy type,
        /// or null for <see cref="EnemyType.Any"/>.
        /// </summary>
        public static string ToBotTypeId(this EnemyType type)
        {
            switch (type)
            {
                case EnemyType.Scav: return "Scav";
                case EnemyType.PMC:   return "PMC";
                case EnemyType.BossA:  return "BossPanther";
                case EnemyType.BossAlleyCat: return "BossAlleyCat";
                case EnemyType.BossLynx:     return "BossLynx";
                case EnemyType.BossTiger:    return "BossTiger";
                case EnemyType.BossJaguar:   return "BossJaguar";
                case EnemyType.BossHellcat:  return "BossHellcat";
                default:              return null;
            }
        }

        /// <summary>
        /// True if the given bot TypeId satisfies a kill task targeting this enemy type.
        /// </summary>
        public static bool Matches(this EnemyType type, string botTypeId)
        {
            if (type == EnemyType.Any) return true;
            return string.Equals(type.ToBotTypeId(), botTypeId);
        }
    }

    [Serializable]
    public abstract class QuestTask
    {
        public abstract QuestTaskType TaskType { get; }
        public string Description;
        public int RequiredCount = 1;
    }

    [Serializable]
    public class FindAndTransferTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.FindAndTransfer;
        public string QuestItemId;
    }

    [Serializable]
    public class KillEnemyTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.KillEnemy;
        public EnemyType EnemyType = EnemyType.Any;
        public bool HeadshotsOnly;

        /// <summary>
        /// When true, the kill counter resets on raid end (extract or KIA) — the
        /// player must reach <see cref="QuestTask.RequiredCount"/> kills inside a
        /// single raid. Default false: progress carries across raids.
        /// Only meaningful on KillEnemyTask in v1; other task types either complete
        /// instantly or aren't time-bounded by raid lifecycle.
        /// </summary>
        public bool InOneRaid;
    }

    [Serializable]
    public class FindPlaceTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.FindPlace;
        public string PlaceId;
    }

    [Serializable]
    public class ExtractTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.Extract;
        public string LevelId;
    }

    [Serializable]
    public class CraftTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.Craft;
        public string ItemId;
    }

    [Serializable]
    public class FindItemTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.FindItem;
        public string ItemId;
        public Vector3 Coordinates;
        public MapId Map;
    }

    /// <summary>
    /// "Sell items totalling X currency" objective. <see cref="QuestTask.RequiredCount"/>
    /// is the cumulative monetary value the player must earn from sales — progress ticks
    /// up by the sale price each time the player completes a transaction. v1 has no
    /// item-category filter (every sale credits the quest); later versions can layer on
    /// an allowed category list / item-tag filter.
    /// </summary>
    [Serializable]
    public class SellItemsTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.SellItems;
    }

    /// <summary>
    /// "Upgrade the <see cref="Kind"/> building to <see cref="QuestTask.RequiredCount"/>"
    /// objective. Progress mirrors the player's current building level — completes the
    /// moment the level reaches the requirement, persists across raids.
    /// </summary>
    [Serializable]
    public class UpgradeBuildingTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.UpgradeBuilding;
        public State.BuildingKind Kind;
    }

    /// <summary>
    /// "Assemble a weapon from <see cref="PayloadId"/> + <see cref="DeliveryId"/>"
    /// objective. Progress ticks every time the player commits a build in the Weapon
    /// Builder whose payload + delivery core IDs match — empty string on either field
    /// means "any". For "Ballistic Shotgun" set PayloadId=BallisticRound, DeliveryId=Scatter.
    /// Persists across raids.
    /// </summary>
    [Serializable]
    public class BuildWeaponTask : QuestTask
    {
        public override QuestTaskType TaskType => QuestTaskType.BuildWeapon;
        public string PayloadId;
        public string DeliveryId;
    }
}
