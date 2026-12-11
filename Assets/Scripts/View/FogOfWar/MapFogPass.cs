using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace View.FogOfWar
{
    internal sealed class MapFogPass : ScriptableRenderPass
    {
        internal Material Material;

        internal MapFogPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        sealed class PassData
        {
            public Material material;
            public Camera camera;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (!resources.cameraDepthTexture.IsValid()) return;
            using var builder = graph.AddRasterRenderPass<PassData>("Map fog zones", out var data);
            data.material = Material;
            data.camera = frame.Get<UniversalCameraData>().camera;
            builder.UseTexture(resources.cameraDepthTexture);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
            {
                foreach (var zone in MapFogZone.Active)
                {
                    if ((pass.camera.cullingMask & (1 << zone.gameObject.layer)) == 0) continue;
                    var properties = zone.GetProperties();
                    if (properties != null)
                        context.cmd.DrawProcedural(Matrix4x4.identity, pass.material, 1,
                            MeshTopology.Triangles, 3, 1, properties);
                }
            });
        }
    }
}
