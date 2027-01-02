using State;
using UnityEngine;
using UnityEngine.UIElements;

namespace View.UI
{
    internal sealed class AtomicVitals
    {
        readonly VisualElement _root;
        readonly Meter _hp;
        readonly Meter _stamina;

        public AtomicVitals(VisualElement root)
        {
            _root = root.Q("vitals");
            _hp = new Meter(_root, "heart");
            _stamina = new Meter(_root, "bolt");
        }

        public void Refresh(RaidState state)
        {
            var player = state?.PlayerEntity;
            if (player == null || !state.HealthMap.TryGetValue(player.Id, out var health))
            {
                _root.style.display = DisplayStyle.None;
                return;
            }
            _root.style.display = DisplayStyle.Flex;
            _hp.Show(health.CurrentHp, health.MaxHp);
            _stamina.Show(player.Stamina, player.MaxStamina);
        }

        sealed class Meter
        {
            readonly VisualElement _fill;
            readonly Label _label;
            int _current = -1, _max = -1;

            public Meter(VisualElement root, string key)
            {
                _fill = root.Q(key + "Fill");
                _label = root.Q<Label>(key + "Value");
            }

            public void Show(float value, float limit)
            {
                int current = Mathf.CeilToInt(value), max = Mathf.CeilToInt(limit);
                if (_current == current && _max == max) return;
                _current = current;
                _max = max;
                _fill.style.width = Length.Percent(max > 0 ? Mathf.Clamp01(value / limit) * 100 : 0);
                _label.text = $"{current} / {max}";
            }
        }
    }

    internal static class AtomicArt
    {
        // Built weapons share one item id, so their picture follows the payload and delivery pair.
        public static string WeaponKey(ItemState item) => item != null && item.HasWeaponConfiguration
            ? $"Icon_Weapon_{item.WeaponConfiguration.Payload.DefinitionId}_{item.WeaponConfiguration.Delivery.DefinitionId}"
            : null;

        public static Texture2D ForWeapon(ItemState item)
        {
            string key = WeaponKey(item);
            return key == null ? null : Resources.Load<Texture2D>("UI/WeaponIcons/" + key);
        }

        // Registry art takes precedence. Only use generic silhouettes for known categories.
        public static Texture2D For(string id)
        {
            string module = id switch
            {
                "Metal_Parts" or "Gunpowder" or "Scatter" or "SingleAction" or
                "Cloth" or "Adhesive" or "Chemicals" or "Plastic" or "BallisticRound" or
                "Plasma" or "LaserCharge" or "Basic_Scope" or "Extended_Mag" or "Long_Barrel" or
                "Stabilized_Stock" or "Recoil_Grip" or "Electronics" => id,
                "Advanced_Scope" => "Basic_Scope",
                "Fast_Reload_Mag" => "Extended_Mag",
                "Short_Barrel" or "AP_Barrel" or "Suppressor" or "Compensator" => "Long_Barrel",
                "Auto" or "LeverAction" or "Overclock_Receiver" => "SingleAction",
                _ => null
            };
            if (module != null) return Resources.Load<Texture2D>("UI/Atomic/" + module);
            var def = ItemDefinition.Get(id);
            string key = def?.Category switch
            {
                ItemCategory.Weapon => id.Contains("Pistol") ? "pistol" : "rifle",
                ItemCategory.Armor => (def.AllowedSlots & ItemSlotType.Helmet) != 0 ? "helmet" : "armor",
                ItemCategory.Meds => id == "Bandage" ? "bandage" : "medkit",
                ItemCategory.Throwable => "grenade",
                ItemCategory.Ammo => "ammo",
                _ => null
            };
            return key == null ? null : Resources.Load<Texture2D>("UI/Atomic/" + key);
        }
    }
}
