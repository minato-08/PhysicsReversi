// The miniature (tilt-shift) look, 2026-12-01: everything nearer or farther than the board's band of
// depth goes soft, the board itself stays sharp. Used by MiniatureBlurFeature with values from MiniatureLens.
// Pass 0 and 1 blur a half-size copy across and then down; pass 2 mixes it in by depth.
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

        // x, y: the sharp band of eye depth (near, far); z, w: how far beyond it the blur reaches full strength.
        float4 _MiniatureBand;
        // x: strength 0..1; y: blur spread in texels of the half-size copy.
        float4 _MiniatureParams;
        // x: the table top's height; y: how far below it the blur reaches full strength. The focus sits
        // on the table top, so the room under the table goes soft even at the board's depth (screen sides).
        float4 _MiniatureGround;
        // The play mat seen from above (x, z min; x, z max): what lies outside it softens with distance.
        float4 _MiniatureArea;
        // x: how far outside the mat (world units) the blur reaches full strength; 0 turns this off.
        float4 _MiniatureAreaParams;
        TEXTURE2D_X(_MiniatureBlurTex);

        // A 9-tap Gaussian along one axis, spread out so a half-size copy blurs widely and cheaply.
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
            Name "Mix By Depth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sharp = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                half4 soft = SAMPLE_TEXTURE2D_X(_MiniatureBlurTex, sampler_LinearClamp, uv);
                float raw = SampleSceneDepth(uv);
                float depth = LinearEyeDepth(raw, _ZBufferParams);
                float nearer = saturate((_MiniatureBand.x - depth) / max(_MiniatureBand.z, 1e-3));
                float farther = saturate((depth - _MiniatureBand.y) / max(_MiniatureBand.w, 1e-3));
                #if UNITY_REVERSED_Z
                    float deviceDepth = raw;
                #else
                    float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);
                float below = saturate((_MiniatureGround.x - world.y) / max(_MiniatureGround.y, 1e-3));
                float outside = 0;
                if (_MiniatureAreaParams.x > 0)
                {
                    float2 away = max(max(_MiniatureArea.xy - world.xz, world.xz - _MiniatureArea.zw), 0);
                    outside = saturate(length(away) / _MiniatureAreaParams.x);
                }
                float t = max(max(max(nearer, farther), below), outside);
                t = t * t * (3.0 - 2.0 * t) * _MiniatureParams.x;
                return lerp(sharp, soft, t);
            }
            ENDHLSL
        }
    }
}
