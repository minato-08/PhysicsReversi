// The miniature look (2026-12-01): depth of field, with a tilt-shift focus laid along the table top.
// Used by MiniatureBlurFeature with values from MiniatureLens. Passes 0 and 1 blur a copy across and
// then down (run at half size, and again at quarter size for a wider blur); pass 2 picks, per pixel,
// how out of focus it is and mixes sharp -> half-size blur -> quarter-size blur, so the blur grows with it.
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
        // x: strength 0..1; y: blur spread in texels of the blurred copies.
        float4 _MiniatureParams;
        TEXTURE2D_X(_MiniatureBlurTex);
        TEXTURE2D_X(_MiniatureWideTex);

        // A 9-tap Gaussian along one axis, spread out so a smaller copy blurs widely and cheaply.
        half4 Blur(float2 uv, float2 axis)
        {
            static const float weights[5] = { 0.2270270, 0.1945946, 0.1216216, 0.0540540, 0.0162162 };
            float2 stepUV = axis * _BlitTexture_TexelSize.xy * _MiniatureParams.y;
            half4 sum = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv) * weights[0];
            UNITY_UNROLL
            for (int i = 1; i < 5; i++)
            {
                sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + stepUV * i) * weights[i];
                sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - stepUV * i) * weights[i];
            }
            return sum;
        }
        ENDHLSL

        Pass
        {
            Name "Blur Across"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return Blur(input.texcoord, float2(1, 0)); }
            ENDHLSL
        }

        Pass
        {
            Name "Blur Down"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return Blur(input.texcoord, float2(0, 1)); }
            ENDHLSL
        }

        Pass
        {
            Name "Mix By Focus"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sharp = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                half4 soft = SAMPLE_TEXTURE2D_X(_MiniatureBlurTex, sampler_LinearClamp, uv);
                half4 wide = SAMPLE_TEXTURE2D_X(_MiniatureWideTex, sampler_LinearClamp, uv);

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

                float t = saturate(max(max(lens, band), max(below, above)) * _MiniatureParams.x);
                // Sharp -> half-size blur over the first half, -> quarter-size blur over the second.
                half4 color = lerp(sharp, soft, saturate(t * 2));
                return lerp(color, wide, saturate(t * 2 - 1));
            }
            ENDHLSL
        }
    }
}
