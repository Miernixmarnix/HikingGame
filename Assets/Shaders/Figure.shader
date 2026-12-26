// The HIXZ figure: one plain, matte color with soft light and shadow. It is lit by the same sun, moon and lamps as the rest
// of the world, but the brightest light goes over into a soft limit, so white never burns out and never gets a glow, and
// a very thin, soft lighter edge keeps the dark colors visible at night.
Shader "Trailhead/Figure"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Edge("Lighter Edge", Range(0, 0.5)) = 0.06
        _Lowest("Lowest Light", Range(0, 0.5)) = 0.02
        _Brightest("Brightest", Range(0.4, 1)) = 0.95
        [HideInInspector] _BaseMap("Unused", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Edge, _Lowest, _Brightest;
        float4 _BaseMap_ST;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            // Softer than a hard ball: the light goes a little further round him.
            half Soft(half3 normal, half3 way) { half d = dot(normal, way) * 0.88 + 0.12; return d > 0 ? d : 0; }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 normal = normalize(i.normal + float3(0, 1e-4, 0)) * (front ? 1 : -1);
                half3 toEye = GetWorldSpaceNormalizeViewDir(i.world);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.positionCS = i.position;
                inputData.normalWS = normal;
                inputData.viewDirectionWS = toEye;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1, 1, 1, 1));
                half3 around = SampleSH(normal);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                around *= lerp(1, GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV).indirectAmbientOcclusion, 0.35); // it is meant for rough ground
                #endif
                // By day the side in the shade gets enough light to look white and not gray.
                around *= lerp(1, 2.8, smoothstep(0.06, 0.3, dot(around, 0.3333)));
                half3 light = around + sun.color * (sun.distanceAttenuation * sun.shadowAttenuation * Soft(normal, sun.direction));

                #if defined(_ADDITIONAL_LIGHTS)
                uint lights = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light one = GetAdditionalLight(k, i.world, half4(1, 1, 1, 1));
                    light += one.color * (one.distanceAttenuation * one.shadowAttenuation * Soft(normal, one.direction));
                }
                #endif
                LIGHT_LOOP_BEGIN(lights)
                    Light one = GetAdditionalLight(lightIndex, i.world, half4(1, 1, 1, 1));
                    light += one.color * (one.distanceAttenuation * one.shadowAttenuation * Soft(normal, one.direction));
                LIGHT_LOOP_END
                #endif

                // White stays white: half of the blue of the sky and the orange of a low sun, and a little more light in the shade.
                light = lerp(light, dot(light, half3(0.3, 0.55, 0.15)), 0.7) + _Lowest;
                // The light goes slowly towards the limit, and its color stays. At night he stays dim.
                half most = max(light.r, max(light.g, light.b));
                half limited = _Brightest * (1 - exp(-most * lerp(1.2, 2.6, smoothstep(0.08, 0.6, most)) / _Brightest));
                light *= limited / max(most, 1e-4);

                // In full light he would look flat, so his round shape keeps a soft shade of its own.
                half facing = saturate(dot(normal, toEye)), aside = dot(normal, sun.direction) * 0.5 + 0.5;
                light *= (0.87 + 0.13 * aside) * (0.92 + 0.08 * facing) * (0.95 + 0.05 * normal.y);

                half3 color = _BaseColor.rgb * light;
                // Light from the sky lies softly on the round parts, so a dark color doesn't look like a hole.
                half edge = pow(1 - facing, 3) + 0.22 * saturate(normal.y * 0.6 + 0.4);
                color += (light * 0.5 + _Lowest * 2) * (_Edge * edge);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            float4 vert(Attributes v) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(v.position.xyz), normal = TransformObjectToWorldNormal(v.normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 way = normalize(_LightPosition - world);
                #else
                float3 way = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, way)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half frag(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };
            Varyings vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
