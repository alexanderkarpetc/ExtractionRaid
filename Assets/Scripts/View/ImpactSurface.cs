using UnityEngine;

namespace View
{
    public enum ImpactSurfaceType
    {
        Default = 0,
        Wood = 1,
        Concrete = 2,
        Metal = 3,
        Stone,
        Brick,
        Asphalt,
        Gravel,
        Dirt,
        Grass,
        Glass,
        Ceramic,
        Plastic,
        Rubber,
        Fabric,
        Paper,
        Water,
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Raid/Impact Surface")]
    public sealed class ImpactSurface : MonoBehaviour
    {
        [Tooltip("Surface for bullet impacts. Applies to this object and child colliders; a closer Impact Surface overrides it. Default explicitly uses the generic surface.")]
        public ImpactSurfaceType Surface = ImpactSurfaceType.Default;

        public string SurfaceId => Audio.SurfaceAudioClassifier.Id(Surface);
    }
}
