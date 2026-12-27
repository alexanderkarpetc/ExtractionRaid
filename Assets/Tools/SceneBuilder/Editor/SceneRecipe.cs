using System;
using UnityEngine;

namespace SceneBuilder.Editor
{
    // One generated level in the Scene Builder window.
    internal sealed class SceneRecipe
    {
        public string Name, Description, ScenePath, RenderFolder;
        public SceneShot[] Shots;
        // Returns false when the user cancels.
        public Func<bool> Build;
        // Captures Shots from the currently open scene.
        public Action Render;

        // Add new levels here.
        public static readonly SceneRecipe[] All =
        {
            UndergroundLabBuilder.Recipe, CatShelterBuilder.Recipe, MilitaryGarageBuilder.Recipe, SchoolBuilder.Recipe,
            ArenaBuilder.Recipe, ConstructionSiteBuilder.Recipe, GasStationBuilder.Recipe,
            TrialBunkerBuilder.Recipe, ShelterBuilder.Recipe,
        };
    }

    internal readonly struct SceneShot
    {
        // Same pitch as the gameplay camera.
        public static Quaternion Rotation => Quaternion.Euler(55f, 0f, 0f);

        public readonly string Name;
        public readonly Vector3 Target;
        public readonly float Distance;

        public SceneShot(string name, float x, float z, float distance)
        {
            Name = name;
            Target = new Vector3(x, 0f, z);
            Distance = distance;
        }
    }
}
