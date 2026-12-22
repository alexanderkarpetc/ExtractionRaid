using System.Collections.Generic;
using State;

namespace View.UI.Inventory
{
    public readonly struct LootSearchFeedback
    {
        public readonly EId Target;
        public readonly bool IsContainer, Searching, Revealed, Suspended;

        public LootSearchFeedback(EId target, bool isContainer, bool searching, bool revealed, bool suspended)
        {
            Target = target;
            IsContainer = isContainer;
            Searching = searching;
            Revealed = revealed;
            Suspended = suspended;
        }
    }

    // Snapshot only the items present on first inspection. Moving a revealed stack
    // or compacting the stash must never reveal the item that takes its place.
    public sealed class LootSearch
    {
        public const float SecondsPerItem = 0.7f;
        readonly HashSet<ItemState> _hidden = new();
        ItemState _current;
        float _elapsed;

        public LootSearch(IReadOnlyList<ItemState> items)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null) _hidden.Add(items[i]);
        }

        public bool IsHidden(ItemState item) => item != null && _hidden.Contains(item);
        public float Progress(ItemState item) => item != null && item == _current
            ? _elapsed / SecondsPerItem : -1f;

        public float Advance(IReadOnlyList<ItemState> items, float seconds) =>
            Advance(items, seconds, out _);

        // Pass unused time to the next source only once this one is fully searched.
        // Only count actual reveals. Removing a hidden item from the source isn't a find.
        public float Advance(IReadOnlyList<ItemState> items, float seconds, out int revealed)
        {
            revealed = 0;
            if (_hidden.Count == 0 || seconds <= 0) return seconds;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!IsHidden(item)) continue;
                if (_current != item)
                {
                    _current = item;
                    _elapsed = 0;
                }
                _elapsed += seconds;
                if (_elapsed < SecondsPerItem) return 0;
                _hidden.Remove(item);
                revealed++;
                seconds = _elapsed - SecondsPerItem;
                _current = null;
                _elapsed = 0;
                if (seconds <= 0) return 0;
            }
            return seconds;
        }
    }
}
