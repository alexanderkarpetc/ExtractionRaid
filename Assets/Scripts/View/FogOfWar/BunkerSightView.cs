using UnityEngine;
using UnityEngine.Rendering;

namespace View.FogOfWar
{
    // Scene-local visual occlusion. Only the attached game camera draws the overlay.
    [RequireComponent(typeof(Camera))]
    public sealed class BunkerSightView : MonoBehaviour
    {
        [SerializeField] Material overlay;
        [SerializeField] Mesh quad;
        [SerializeField] Transform arrival;
        [SerializeField] BoxCollider[] partitions = System.Array.Empty<BoxCollider>();
        [SerializeField] Vector4 limits; // min XZ, max XZ

        readonly Vector4[] segments = new Vector4[32];
        MaterialPropertyBlock properties;
        Camera target;
        PlayerView player;

        void OnEnable()
        {
            target = GetComponent<Camera>();
            properties = new MaterialPropertyBlock();
            int count = 0;
            if (partitions.Length > segments.Length)
                Debug.LogError("Bunker sight supports up to 32 partitions.", this);
            foreach (var wall in partitions)
            {
                if (!wall || count == segments.Length) continue;
                var b = wall.bounds;
                // The station's fixed walls run along the world axes.
                segments[count++] = b.size.x > b.size.z
                    ? new Vector4(b.min.x, b.center.z, b.max.x, b.center.z)
                    : new Vector4(b.center.x, b.min.z, b.center.x, b.max.z);
            }
            properties.SetVectorArray("_Walls", segments);
            properties.SetInt("_WallCount", count);
            properties.SetVector("_Limits", limits);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (cam != target || !overlay || !quad || !arrival) return;
            if (!player) player = FindFirstObjectByType<PlayerView>();
            var origin = player ? player.transform.position : arrival.position;
            properties.SetVector("_Eye", origin);
            var settings = new RenderParams(overlay)
            {
                camera = cam, matProps = properties, receiveShadows = false,
                shadowCastingMode = ShadowCastingMode.Off,
                worldBounds = new Bounds(cam.transform.position, Vector3.one * 100f)
            };
            Graphics.RenderMesh(settings, quad, 0, Matrix4x4.identity);
        }
    }
}
