using System;
using UnityEngine;

namespace View.Audio
{
    public static class SurfaceAudioClassifier
    {
        static readonly string[] Ids = Array.ConvertAll(
            (ImpactSurfaceType[])Enum.GetValues(typeof(ImpactSurfaceType)),
            type => type == ImpactSurfaceType.Default ? "surface" : type.ToString().ToLowerInvariant());

        public static int Count => Ids.Length;
        public static string Id(ImpactSurfaceType type) =>
            (uint)type < Ids.Length ? Ids[(int)type] : "surface";

        static readonly string[] VehicleNames =
        {
            "sedan", "truck", "jeep", "ambulance", "campervan", "policecar", "schoolbus", "forklift",
            "deliveryvan", "motorhome", "tankertrailer", "personnelcarrier", "hatchback", "pickuptruck",
            "railcar", "metropassengercar", "metrodrivingcar", "locomotive", "parked car", "patrol car"
        };

        static bool IsVehicle(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var hint in VehicleNames)
                if (name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            // Match Car_01 and Wrecked Car without treating carpet or cardboard as a car.
            for (int i = name.IndexOf("car", StringComparison.OrdinalIgnoreCase); i >= 0;
                 i = name.IndexOf("car", i + 3, StringComparison.OrdinalIgnoreCase))
                if ((i == 0 || !char.IsLetter(name[i - 1])) &&
                    (i + 3 == name.Length || !char.IsLetter(name[i + 3]))) return true;
            return false;
        }

        // Specific prop names precede broad material hints (e.g. road guardrails and wooden fences).
        static readonly (ImpactSurfaceType Type, string[] Hints)[] Rules =
        {
            (ImpactSurfaceType.Rubber, new[] { "tire", "tyre", "rubber", "carwheel" }),
            (ImpactSurfaceType.Glass, new[] { "glass", "windowpane", "windshield", "mirror" }),
            (ImpactSurfaceType.Ceramic, new[] { "ceramic", "porcelain", "tile", "bathtub", "toilet", "pedestalsink" }),
            (ImpactSurfaceType.Fabric, new[] { "fabric", "cloth", "canvas", "carpet", "tent_", "tent(", "mattress", "armchair", "sofa", "sleepingbag", "curtain" }),
            (ImpactSurfaceType.Paper, new[] { "paper", "cardboard", "bookpile", "poster" }),
            (ImpactSurfaceType.Plastic, new[] { "plastic", "polymer", "trafficcone", "carbattery", "portableradio" }),
            (ImpactSurfaceType.Water, new[] { "water", "puddle", "pond", "river" }),
            (ImpactSurfaceType.Wood, new[] { "wood", "plank", "timber", "lumber", "pallet", "oakpine", "workbench",
                "kitchencabinet", "gallerybench", "treepine", "treemaple", "treestump", "_tree", "hatchet" }),
            (ImpactSurfaceType.Brick, new[] { "brick", "masonry" }),
            (ImpactSurfaceType.Gravel, new[] { "gravel", "pebble", "shingle" }),
            (ImpactSurfaceType.Grass, new[] { "grass", "turf", "bush", "foliage", "leaves", "vine", "flower", "liana" }),
            (ImpactSurfaceType.Dirt, new[] { "dirt", "soil", "sand", "mud", "groundpit", "sawdust" }),
            (ImpactSurfaceType.Stone, new[] { "stone", "rock", "boulder", "granite" }),
            (ImpactSurfaceType.Metal, new[] { "metal", "steel", "iron_", "iron ", "aluminium", "aluminum", "fence", "vehicle",
                "guardrail", "railway", "carhood", "cardoor", "carengine", "container", "locker", "drum", "barrel", "gate", "pipe", "grate",
                "bollard", "generator", "manhole", "refrigerator", "instrumentcart", "rangeplate", "securitydoor", "militarycrate",
                "communicationtower", "satellitedish", "cargolift", "controlconsole", "electricalcabinet", "electricalpanel",
                "transformer", "fuelpump", "mcrate", "dumpster", "jerrycan", "robot", "filingcabinet",
                "rangeduck", "rangetarget", "storeshelf", "automaton", "airconditioner", "washingmachine", "tablesaw",
                "extinguisher", "conveyor", "streetlamp" }),
            (ImpactSurfaceType.Asphalt, new[] { "asphalt", "road", "intersection", "intersaction", "tarmac" }),
            (ImpactSurfaceType.Concrete, new[] { "concrete", "cement", "pavement", "floor", "wall", "plaster" })
        };

        public static ImpactSurfaceType? Identify(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (IsVehicle(name)) return ImpactSurfaceType.Metal;
            if (string.Equals(name, "tree", StringComparison.OrdinalIgnoreCase)) return ImpactSurfaceType.Wood;
            if (string.Equals(name, "iron", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "tin", StringComparison.OrdinalIgnoreCase)) return ImpactSurfaceType.Metal;
            foreach (var (type, hints) in Rules)
                foreach (var hint in hints)
                    if (name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0) return type;
            return null;
        }

        // Keep the original visual fallback independent from the more detailed audio mapping.
        static readonly string[] MetalKeywords =
        {
            "metal", "steel", "iron", "aluminium", "aluminum", "tin", "fence", "vehicle"
        };

        public static string Resolve(Collider collider)
        {
            if (collider == null) return "surface";
            var authoredSurface = collider.GetComponentInParent<ImpactSurface>();
            if (authoredSurface != null) return authoredSurface.SurfaceId;

            if (ContainsMetalKeyword(collider.sharedMaterial != null ? collider.sharedMaterial.name : null))
                return "metal";

            var renderer = collider.GetComponentInParent<Renderer>();
            if (renderer != null)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && ContainsMetalKeyword(materials[i].name))
                        return "metal";
            }
            return "surface";
        }

        static bool ContainsMetalKeyword(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < MetalKeywords.Length; i++)
                if (value.IndexOf(MetalKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        public static string ResolveAudio(Collider collider, Vector3 point = default, FootstepSurfaceProbe ground = null)
        {
            if (collider == null) return "surface";
            var marker = collider.GetComponentInParent<ImpactSurface>();
            if (marker != null && marker.Surface != ImpactSurfaceType.Default) return marker.SurfaceId;
            if (collider is TerrainCollider terrain && ground != null)
                return ground.TerrainImpact(terrain, point);

            // Vehicle colliders often sit below a renamed prefab and use a shared scene material.
            for (var part = collider.transform; part != null; part = part.parent)
                if (IsVehicle(part.name)) return "metal";
            if (marker != null)
                return Id(Identify(marker.name) ?? ImpactSurfaceType.Default);

            var physics = collider.sharedMaterial;
            var type = Identify(physics != null ? physics.name : null);
            if (type.HasValue) return Id(type.Value);

            // Atlas materials can cover many props. Prefer the specific collider over its atlas.
            type = Identify(collider.name);
            if (type.HasValue) return Id(type.Value);
            var renderer = collider.GetComponentInParent<Renderer>();
            if (renderer != null)
                foreach (var material in renderer.sharedMaterials)
                {
                    type = Identify(material != null ? material.name : null);
                    if (type.HasValue) return Id(type.Value);
                }

            var parent = collider.transform.parent;
            for (int i = 0; parent != null && i < 3; i++, parent = parent.parent)
            {
                type = Identify(parent.name);
                if (type.HasValue) return Id(type.Value);
            }
            return "surface";
        }
    }
}
