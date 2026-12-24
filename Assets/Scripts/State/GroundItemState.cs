using UnityEngine;

namespace State
{
    public class GroundItemState
    {
        public EId Id;
        public string DefinitionId;
        public Vector3 Position;
        public int StackCount = 1;
        // Derived each tick by LootSystem.UpdateWallBlocking; only meaningful within LootRange.
        public bool IsBehindWall;

        // Consumable resource pool (e.g. medkit charge). Preserved through
        // inventory → ground → inventory so a half-used medkit isn't refilled
        // by dropping it. -1 = full/uninitialized.
        public int Resource = -1;

        // Armor durability, preserved the same way so dropping worn armor doesn't
        // repair it. -1 = ItemDefinition defaults (full).
        public float CurrentDurability = -1f;
        public float MaxDurability = -1f;

        // Weapon-builder composition (only populated for weapon items).
        // Preserved through inventory → ground → inventory cycles so dropped
        // weapons keep their build.
        public bool HasWeaponConfiguration;
        public WeaponConfiguration WeaponConfiguration;

        public string DisplayName => ItemDefinition.Get(DefinitionId)?.DisplayName ?? DefinitionId;

        public static GroundItemState Create(EId id, string definitionId, Vector3 position, int stackCount = 1, int resource = -1)
        {
            return new GroundItemState
            {
                Id = id,
                DefinitionId = definitionId,
                Position = position,
                StackCount = stackCount,
                Resource = resource,
            };
        }

        public static GroundItemState CreateWeapon(EId id, string definitionId, Vector3 position,
            WeaponConfiguration configuration)
        {
            return new GroundItemState
            {
                Id = id,
                DefinitionId = definitionId,
                Position = position,
                StackCount = 1,
                HasWeaponConfiguration = true,
                WeaponConfiguration = configuration,
            };
        }

        /// <summary>The inventory item this ground item stands for, with all its instance data.</summary>
        public ItemState ToItem()
        {
            var item = HasWeaponConfiguration
                ? ItemState.CreateWeapon(Id, DefinitionId, WeaponConfiguration)
                : ItemState.Create(Id, DefinitionId, StackCount);
            if (!HasWeaponConfiguration) item.Resource = Resource;
            item.CurrentDurability = CurrentDurability;
            item.MaxDurability = MaxDurability;
            return item;
        }
    }
}
