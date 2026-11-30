// Screen-space contact shadows (2026-11-30): the only shadows in the toon trial. For every pixel,
// the shader rebuilds the world point drawn there from the depth texture and steps a short way
// toward the sun. If something drawn on screen lies in front of one of those steps (within a
// thickness), the point is in that thing's shadow. So shadows appear only where things touch or
// nearly touch: under feet, along a resting stone's edge, beneath a stone held low. They follow
// the real shapes, are crisp at the contact and fade with distance, and never reach far.
// Drawn by ScreenContactShadows on a quad that covers the screen; it multiplies what is there.
// Needs the camera depth texture (the toon setup turns it on for the game camera).
Shader "PhysicsReversi/ScreenContactShadow"
{
    Properties
    {
        _ShadowTint ("Shadow Tint", Color) = (0.6, 0.565, 0.8, 1)
        _Amount ("Amount", Range(0, 1)) = 0.9
        _Distance ("Distance (world)", Range(0.05, 4)) = 2
        _Thickness ("Thickness (world)", Range(0.05, 3)) = 1.5
        _Steps ("Steps", Range(4, 32)) = 24
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ScreenContactShadow"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowTint;
                half _Amount;
                float _Distance;
                float _Thickness;
                float _Steps;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            // The quad's corners are -0.5..0.5: stretched over the whole screen, wherever it is.
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = float4(input.positionOS.xy * 2, UNITY_NEAR_CLIP_VALUE, 1);
                #if UNITY_REVERSED_Z
                    output.positionCS.z = 1;
                #endif
                return output;
            }

            float RawDepth(float2 uv)
            {
                #if UNITY_REVERSED_Z
                    return SampleSceneDepth(uv);
                #else
                    return lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(uv));
                #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = RawDepth(uv);
                #if UNITY_REVERSED_Z
                    clip(depth - 1e-6);          // nothing drawn here (the sky)
                #else
                    clip(1 - 1e-6 - depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);

                // The surface's normal, turned toward the camera (the sign of the screen
                // derivatives flips between platforms).
                float3 normal = normalize(cross(ddy(world), ddx(world)));
                float3 toCamera = normalize(GetCameraPositionWS() - world);
                if (dot(normal, toCamera) < 0) normal = -normal;
                float3 l = normalize(_MainLightPosition.xyz);
                // A surface turned away from the sun is already dark in the toon shading.
                clip(dot(normal, l) - 0.02);

                // Steps toward the sun, starting just off the surface; jittered per pixel so the
                // steps do not show as rings.
                float steps = max(4, round(_Steps));
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                float3 start = world + normal * 0.03;
                float hit = 0;
                for (int i = 0; i < 32; i++)
                {
                    if (i >= steps) break;
                    float t = (i + jitter) / steps;
                    float3 p = start + l * (_Distance * t);
                    float4 clipPos = TransformWorldToHClip(p);
                    if (clipPos.w <= 0) break;
                    float4 screen = ComputeScreenPos(clipPos);
                    float2 suv = screen.xy / screen.w;
                    if (any(suv < 0) || any(suv > 1)) break;
                    float sceneEye = LinearEyeDepth(RawDepth(suv), _ZBufferParams);
                    float stepEye = clipPos.w;
                    float inFront = stepEye - sceneEye;
                    // Something drawn in front of the step, and not so far in front that it is
                    // a different thing well away from it.
                    if (inFront > 0.02 && inFront < _Thickness)
                    {
                        // Closer blockers give darker, crisper shadow.
                        hit = 1 - t * t;
                        break;
                    }
                }
                clip(hit - 0.001);

                half3 multiply = lerp(half3(1, 1, 1), _ShadowTint.rgb, _Amount * hit);
                half fogFactor = ComputeFogFactor(TransformWorldToHClip(world).z);
                multiply = MixFogColor(multiply, half3(1, 1, 1), fogFactor);
                return half4(multiply, 1);
            }
            ENDHLSL
        }
    }
}
