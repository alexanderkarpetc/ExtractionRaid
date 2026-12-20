using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace View.FogOfWar
{
    internal sealed class MapFogPass : ScriptableRenderPass
    {
        internal Material Material;
        readonly Plane[] planes = new Plane[6];
        readonly List<MaterialPropertyBlock> visible = new();

        internal MapFogPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        }

        sealed class PassData
        {
            public Material material;
            public readonly List<MaterialPropertyBlock> zones = new();
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var cameraData = frame.Get<UniversalCameraData>();
            GeometryUtility.CalculateFrustumPlanes(cameraData.GetProjectionMatrix() * cameraData.GetViewMatrix(), planes);
            int mask = cameraData.camera.cullingMask;
            visible.Clear();
            foreach (var zone in MapFogZone.Active)
            {
                if ((mask & (1 << zone.gameObject.layer)) == 0) continue;
                var block = zone.GetVisibleProperties(planes);
                if (block != null) visible.Add(block);
            }
            if (visible.Count == 0) return;

            var resources = frame.Get<UniversalResourceData>();
            using var builder = graph.AddRasterRenderPass<PassData>("Map fog zones", out var data);
            data.material = Material;
            // Keep a per-camera snapshot for deferred RenderGraph execution.
            data.zones.Clear();
            data.zones.AddRange(visible);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
            {
                foreach (var properties in pass.zones)
                    context.cmd.DrawProcedural(Matrix4x4.identity, pass.material, 1,
                        MeshTopology.Triangles, 3, 1, properties);
            });
        }
    }
}
