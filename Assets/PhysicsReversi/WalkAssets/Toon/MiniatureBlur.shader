// The miniature look (2026-12-01): depth of field, with a tilt-shift focus laid along the table top.
// Used by MiniatureBlurFeature with values from MiniatureLens. Each pixel is blurred over a disc whose
// size grows with how out of focus it is (a gather, like a lens), instead of cross-fading a sharp picture
// with a blurred one: a cross-fade left a crisp outline with a soft haze laid over it, and smeared sharp
// things' colours into the blur around them (2026-12-01).
//  Pass 0 (half size): how out of focus each pixel is goes into alpha; the colour leans to the blurrier pixels.
//  Pass 1 (half size): gather over a disc of that size; a neighbour only counts if its own blur reaches here,
//                      so in-focus things do not bleed into the blur beside them.
//  Pass 2 (half size): a small tent to smooth the gather's sampling pattern.
//  Pass 3 (full size): sharp where in focus, the blurred copy elsewhere (the hand-over is under 2 pixels wide).
Shader "Hidden/PhysicsReversi/MiniatureBlur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        // Ordinary depth of field. x: focus distance (eye depth); y: relative defocus |d - focus| / d kept
        // sharp (it covers the board); z: the further relative defocus over which the blur grows to full.
        float4 _MiniatureFocus;
        // Tilt-shift band on the ground, measured along _MiniatureAxis: x, y the sharp span (near, far),
        // z, w how far beyond it (world units) the blur grows to full.
        float4 _MiniatureBand;
        // xy: the camera's forward direction flattened onto the ground (x, z), normalised.
        float4 _MiniatureAxis;
        // Height off the table top (the tilt-shift focus plane). x: the table top's height; y: how far below
        // it the blur grows to full; z: height above it kept sharp (figures, held stones); w: how far above that.
        float4 _MiniatureGround;
        // x: strength 0..1; y: the largest blur's radius, in pixels of a 1080-pixel-high picture.
        float4 _MiniatureParams;
        TEXTURE2D_X(_MiniatureBlurTex);

        #define GATHER_TAPS 64
        #define GOLDEN_ANGLE 2.39996323

        // How out of focus the point seen at uv is, 0 (sharp) .. 1 (the largest blur).
        float Defocus(float2 uv)
        {
            float raw = SampleSceneDepth(uv);
            float depth = LinearEyeDepth(raw, _ZBufferParams);
            #if UNITY_REVERSED_Z
                float deviceDepth = raw;
            #else
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
            float3 world = ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);

            // 1. Depth of field: a lens blurs in proportion to |d - focus| / d.
            float defocus = abs(depth - _MiniatureFocus.x) / max(depth, 1e-3);
            float lens = saturate((defocus - _MiniatureFocus.y) / max(_MiniatureFocus.z, 1e-3));
            // 2. Tilt-shift: the band across the screen on the ground (nearer and farther than the board).
            float along = dot(world.xz, _MiniatureAxis.xy);
            float band = max(saturate((_MiniatureBand.x - along) / max(_MiniatureBand.z, 1e-3)),
                             saturate((along - _MiniatureBand.y) / max(_MiniatureBand.w, 1e-3)));
            // 3. Off the table top, the tilted focus plane: below it (the floor) and high above it.
            float below = saturate((_MiniatureGround.x - world.y) / max(_MiniatureGround.y, 1e-3));
            float above = saturate((world.y - _MiniatureGround.x - _MiniatureGround.z) / max(_MiniatureGround.w, 1e-3));

            return saturate(max(max(lens, band), max(below, above)) * _MiniatureParams.x);
        }

        // The largest blur's radius in texels of a picture `height` pixels high.
        float MaxRadius(float height) { return _MiniatureParams.y * height / 1080.0; }
        ENDHLSL

        Pass
        {
            Name "Defocus To Half"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                // The four full-size pixels under this half-size one.
                float2 t = _BlitTexture_TexelSize.xy * .5;
                float2 uv0 = input.texcoord + float2(-t.x, -t.y), uv1 = input.texcoord + float2(t.x, -t.y);
                float2 uv2 = input.texcoord + float2(-t.x, t.y), uv3 = input.texcoord + float2(t.x, t.y);
                float c0 = Defocus(uv0), c1 = Defocus(uv1), c2 = Defocus(uv2), c3 = Defocus(uv3);
                // Weighted to the blurrier ones, so a sharp edge's colour does not ride into the blur beside it.
                float w0 = c0 + 1e-3, w1 = c1 + 1e-3, w2 = c2 + 1e-3, w3 = c3 + 1e-3;
                float3 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv0).rgb * w0
                             + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv1).rgb * w1
                             + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv2).rgb * w2
                             + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv3).rgb * w3;
                return half4(color / (w0 + w1 + w2 + w3), max(max(c0, c1), max(c2, c3)));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Gather"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 centre = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                float maxRadius = MaxRadius(_BlitTexture_TexelSize.w);
                float radius = centre.a * maxRadius;
                if (radius < .5) return centre;

                float3 sum = centre.rgb;
                float weight = 1;
                UNITY_LOOP
                for (int i = 0; i < GATHER_TAPS; i++)
                {
                    // A golden-angle spiral fills the disc evenly.
                    float r = sqrt((i + .5) / GATHER_TAPS) * radius;
                    float angle = i * GOLDEN_ANGLE;
                    float2 offset = float2(cos(angle), sin(angle)) * r;
                    half4 tap = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + offset * _BlitTexture_TexelSize.xy, 0);
                    // Counts only if the neighbour's own blur reaches this far: in-focus things stay put.
                    float w = saturate(tap.a * maxRadius - r + 1);
                    sum += tap.rgb * w;
                    weight += w;
                }
                return half4(sum / weight, centre.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 t = _BlitTexture_TexelSize.xy * .5;
                half4 sum = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord + float2(-t.x, -t.y))
                          + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord + float2(t.x, -t.y))
                          + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord + float2(-t.x, t.y))
                          + SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord + float2(t.x, t.y));
                return sum * .25;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Compose"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sharp = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                half4 soft = SAMPLE_TEXTURE2D_X(_MiniatureBlurTex, sampler_LinearClamp, uv);
                // The blur's radius here in full-size pixels; hand over to the blurred copy within 2 of them,
                // where the two hardly differ, so no sharp outline shows through a soft one.
                float radius = Defocus(uv) * MaxRadius(_BlitTexture_TexelSize.w);
                return half4(lerp(sharp.rgb, soft.rgb, saturate(radius * .5)), sharp.a);
            }
            ENDHLSL
        }
    }
}
