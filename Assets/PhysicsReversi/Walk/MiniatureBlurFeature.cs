using UnityEngine;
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
            static readonly int WideTex = Shader.PropertyToID("_MiniatureWideTex");

            sealed class MixData
            {
                public Material material;
                public TextureHandle source, blurred, wide;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;

                var full = renderGraph.GetTextureDesc(source);
                full.name = "_MiniatureSharp"; full.clearBuffer = false;
                full.msaaSamples = MSAASamples.None; full.depthBufferBits = DepthBits.None;
                var half = full;
                half.width = Mathf.Max(1, full.width / 2); half.height = Mathf.Max(1, full.height / 2);
                half.name = "_MiniatureBlurA"; half.filterMode = FilterMode.Bilinear;
                var a = renderGraph.CreateTexture(half);
                half.name = "_MiniatureBlurB";
                var b = renderGraph.CreateTexture(half);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, a, material, 0), "Miniature Blur Across");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(a, b, material, 1), "Miniature Blur Down");
                // A second, wider blur at quarter size from the first, so the blur can grow with distance:
                // sharp -> the half-size blur -> the quarter-size blur (2026-12-01).
                var quarter = half;
                quarter.width = Mathf.Max(1, half.width / 2); quarter.height = Mathf.Max(1, half.height / 2);
                quarter.name = "_MiniatureBlurC";
                var c = renderGraph.CreateTexture(quarter);
                quarter.name = "_MiniatureBlurD";
                var d2 = renderGraph.CreateTexture(quarter);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(b, c, material, 0), "Miniature Wide Blur Across");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(c, d2, material, 1), "Miniature Wide Blur Down");

                full.name = "_MiniatureResult";
                var result = renderGraph.CreateTexture(full);
                using (var builder = renderGraph.AddRasterRenderPass<MixData>("Miniature Mix By Depth", out var data))
                {
                    data.material = material; data.source = source; data.blurred = b; data.wide = d2;
                    builder.UseTexture(source);
                    builder.UseTexture(b);
                    builder.UseTexture(d2);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.SetRenderAttachment(result, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (MixData d, RasterGraphContext context) =>
                    {
                        d.material.SetTexture(BlurTex, d.blurred);
                        d.material.SetTexture(WideTex, d.wide);
                        Blitter.BlitTexture(context.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 2);
                    });
                }
                resources.cameraColor = result;
            }
        }
    }
}
