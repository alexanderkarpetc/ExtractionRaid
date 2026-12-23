using Adapters;
using Constants;
using State;

namespace Systems
{
    public enum CraftBlocker { None, MissingMaterials, BackpackFull, InvalidRecipe }

    public static class CraftingSystem
    {
        public static int CountIngredient(InventoryState inv, string definitionId)
        {
            int total = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var item = inv.Backpack[i];
                if (item != null && item.DefinitionId == definitionId)
                    total += item.StackCount;
            }
            return total;
        }

        public static bool CanCraft(InventoryState inv, in CraftRecipe recipe) =>
            Check(inv, recipe) == CraftBlocker.None;

        public static CraftBlocker Check(InventoryState inv, in CraftRecipe recipe) =>
            Plan(inv, recipe, stackalloc int[InventoryState.BackpackSize]);

        // Preview and commit use the same payment order. A consumed stack can free
        // the last slot needed for the output even when the backpack starts full.
        static CraftBlocker Plan(InventoryState inv, in CraftRecipe recipe, System.Span<int> counts)
        {
            if (string.IsNullOrEmpty(recipe.ResultItemId) || recipe.Ingredients == null)
                return CraftBlocker.InvalidRecipe;
            var result = ItemDefinition.Get(recipe.ResultItemId);
            if (result == null || recipe.ResultCount <= 0) return CraftBlocker.InvalidRecipe;
            for (int i = 0; i < counts.Length; i++)
                counts[i] = inv.Backpack[i]?.StackCount ?? 0;

            foreach (var part in recipe.Ingredients)
            {
                int needed = part.Count;
                for (int i = 0; i < counts.Length && needed > 0; i++)
                {
                    if (inv.Backpack[i]?.DefinitionId != part.DefinitionId) continue;
                    int take = System.Math.Min(needed, counts[i]);
                    counts[i] -= take;
                    needed -= take;
                }
                if (needed > 0) return CraftBlocker.MissingMaterials;
            }

            int left = recipe.ResultCount;
            int limit = System.Math.Max(1, result.MaxStackSize);
            for (int i = 0; i < counts.Length && left > 0; i++)
            {
                var item = inv.Backpack[i];
                if (counts[i] == 0) left -= limit;
                else if (item.DefinitionId == recipe.ResultItemId && InventorySystem.CanStack(item))
                    left -= System.Math.Max(0, limit - counts[i]);
            }
            return left > 0 ? CraftBlocker.BackpackFull : CraftBlocker.None;
        }

        public static bool TryCraft(RaidState state, InventoryState inventory, string recipeId,
            IRaidEvents events = null)
        {
            if (!CraftConstants.TryGet(recipeId, out var recipe))
                return false;

            System.Span<int> counts = stackalloc int[InventoryState.BackpackSize];
            if (Plan(inventory, recipe, counts) != CraftBlocker.None)
                return false;

            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] == 0) inventory.Backpack[i] = null;
                else inventory.Backpack[i].StackCount = counts[i];
            }

            InventorySystem.ClearStaleQuickSlotBindings(inventory);
            InventorySystem.AddToBackpack(inventory, recipe.ResultItemId, recipe.ResultCount, state.AllocateEId);
            events?.ItemCrafted();
            return true;
        }
    }
}
