using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PhysicsReversi.Walk
{
    // The miniature (tilt-shift) look (2026-12-01): blurs what lies nearer or farther than the board,
    // so the table reads as a small world photographed up close. Runs before post-processing, so the
    // colour grading and the title's own blur apply on top. The band and strength come from MiniatureLens
    // on the camera; without one (or at strength 0) the pass is skipped. Added to PC_Renderer by the
    // menu Add Miniature Lens (Trial).
    public sealed class MiniatureBlurFeature : ScriptableRendererFeature
    {
        public Shader shader;
        Material material;
        BlurPass pass;

        public override void Create()
        {
            pass = new BlurPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (shader == null || renderingData.cameraData.cameraType != CameraType.Game) return;
            var lens = MiniatureLens.ActiveFor(renderingData.cameraData.camera);
            if (lens == null || lens.strength <= 0) return;
            if (material == null) material = CoreUtils.CreateEngineMaterial(shader);
            pass.material = material;
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            pass.requiresIntermediateTexture = true;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        sealed class BlurPass : ScriptableRenderPass
        {
            public Material material;
            static readonly int BlurTex = Shader.PropertyToID("_MiniatureBlurTex");

            static GraphicsFormat HalfFormat() =>
                SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Render)
                    ? GraphicsFormat.R16G16B16A16_SFloat : GraphicsFormat.R8G8B8A8_UNorm;

            sealed class MixData
            {
                public Material material;
                public TextureHandle source, blurred;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;

                var full = renderGraph.GetTextureDesc(source);
                full.name = "_MiniatureSharp"; full.clearBuffer = false;
                full.msaaSamples = MSAASamples.None; full.depthBufferBits = DepthBits.None;
                // Half size, with an alpha channel for how out of focus each pixel is (the camera's own
                // colour format may have none).
                var half = full;
                half.width = Mathf.Max(1, full.width / 2); half.height = Mathf.Max(1, full.height / 2);
                half.colorFormat = HalfFormat();
                half.name = "_MiniatureBlurA"; half.filterMode = FilterMode.Bilinear;
                var a = renderGraph.CreateTexture(half);
                half.name = "_MiniatureBlurB";
                var b = renderGraph.CreateTexture(half);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, a, material, 0), "Miniature Defocus To Half");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(a, b, material, 1), "Miniature Gather");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(b, a, material, 2), "Miniature Smooth");

                full.name = "_MiniatureResult";
                var result = renderGraph.CreateTexture(full);
                using (var builder = renderGraph.AddRasterRenderPass<MixData>("Miniature Compose", out var data))
                {
                    data.material = material; data.source = source; data.blurred = a;
                    builder.UseTexture(source);
                    builder.UseTexture(a);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.SetRenderAttachment(result, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (MixData d, RasterGraphContext context) =>
                    {
                        d.material.SetTexture(BlurTex, d.blurred);
                        Blitter.BlitTexture(context.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 3);
                    });
                }
                resources.cameraColor = result;
            }
        }
    }
}
