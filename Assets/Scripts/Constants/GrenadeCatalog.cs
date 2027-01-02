using State;
using UnityEngine;

namespace Constants
{
    /// <summary>Immutable numbers of one grenade type.</summary>
    public sealed class GrenadeSpec
    {
        public GrenadeType Type;
        public string ItemId;
        public float Damage;          // at the centre, fades to zero at the edge
        public float Radius;
        public float FuseTime;        // safety limit counted from the throw
        public float ImpactFuse;      // delay after the first hit on the world, 0 = bursts on contact
        public bool BurstsOnBodies;   // characters set it off too
        public float StunTime;
        public float BossStunTime;
        public float FireTime;        // how long the puddle burns, 0 = no puddle
        public Color Color;           // aim line, radius ring and effects
    }

    public static class GrenadeCatalog
    {
        public static readonly GrenadeSpec Frag = new()
        {
            Type = GrenadeType.Frag,
            ItemId = "Grenade",
            Damage = 120f,
            Radius = 5f,
            FuseTime = 4f,
            ImpactFuse = 1f,
            Color = new Color(1f, 0.30f, 0.05f),
        };

        public static readonly GrenadeSpec Shock = new()
        {
            Type = GrenadeType.Shock,
            ItemId = "Grenade_Shock",
            Damage = 15f,
            Radius = 4.5f,
            FuseTime = 4f,
            ImpactFuse = 0.5f,
            StunTime = 3.5f,
            BossStunTime = 1.2f,
            Color = new Color(0.25f, 0.80f, 1f),
        };

        public static readonly GrenadeSpec Fire = new()
        {
            Type = GrenadeType.Fire,
            ItemId = "Grenade_Fire",
            Damage = 20f,
            Radius = 3.2f,
            FuseTime = 5f,
            ImpactFuse = 0f,
            BurstsOnBodies = true,
            FireTime = 7f,
            Color = new Color(1f, 0.62f, 0.10f),
        };

        // Weaker and tighter than the frag, but gives no time to run.
        public static readonly GrenadeSpec Impact = new()
        {
            Type = GrenadeType.Impact,
            ItemId = "Grenade_Impact",
            Damage = 90f,
            Radius = 3f,
            FuseTime = 5f,
            ImpactFuse = 0f,
            BurstsOnBodies = true,
            Color = new Color(1f, 0.12f, 0.30f),
        };

        static readonly GrenadeSpec[] All = { Frag, Shock, Fire, Impact };

        public static int Count => All.Length;

        public static GrenadeSpec Get(GrenadeType type) => All[(int)type];

        /// <summary>Null when the item is not a grenade.</summary>
        public static GrenadeSpec ByItem(string itemId)
        {
            foreach (var spec in All)
                if (spec.ItemId == itemId) return spec;
            return null;
        }
    }
}
