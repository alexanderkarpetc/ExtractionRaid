using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace View.UI.Inventory
{
    // One separable filter on the live game camera. UI, minimap capture and scene view stay sharp.
    internal sealed class InventoryBackdrop : ScriptableRenderPass, System.IDisposable
    {
        readonly Material _material;

        public InventoryBackdrop()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            var shader = Resources.Load<Shader>("UI/Atomic/WorldBlur");
            if (shader != null) _material = CoreUtils.CreateEngineMaterial(shader);
        }

        public void SetVisible(bool visible)
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            if (visible && _material) RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        public void Dispose()
        {
            SetVisible(false);
            CoreUtils.Destroy(_material);
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera != Camera.main) return;
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                data.scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.name = "Inventory backdrop";
            var output = graph.CreateTexture(desc);
            desc.width = Mathf.Max(1, desc.width / 4);
            desc.height = Mathf.Max(1, desc.height / 4);
            desc.name = "Inventory quarter resolution";
            var reduced = graph.CreateTexture(desc);
            desc.name = "Inventory filtered";
            var filtered = graph.CreateTexture(desc);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, reduced, _material, 0), "Inventory downsample");
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(reduced, filtered, _material, 1), "Inventory horizontal");
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(filtered, output, _material, 2), "Inventory vertical");
            resources.cameraColor = output;
        }
    }
}
