// A notch cut into bark: a lens shape with torn edges, a dark upper side and a pale lower side.
// Drawn on top of the bark, before the fog. See CutMarks.cs.
Shader "Trailhead/Cut Mark"
{
    Properties
    {
        _Rim ("Torn Edge", Color) = (0.93, 0.80, 0.60, 1)
        _Upper ("Upper Side", Color) = (0.36, 0.25, 0.17, 1)
        _Lower ("Lower Side", Color) = (0.82, 0.64, 0.44, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+40" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Rim, _Upper, _Lower;
            CBUFFER_END
            float _Strength, _Seed;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Rough(float x) { return frac(sin(floor(x) * 12.9898 + _Seed * 78.233) * 43758.5453); }

            half4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y;
                float open = 1 - pow(abs(x), 1.7);
                // The edge is torn: straight pieces of different length above and below.
                float piece = x * 5 + (y > 0 ? 20 : 40), along = frac(piece);
                open *= 0.72 + 0.28 * lerp(Rough(piece), Rough(piece + 1), along);
                float d = abs(y) / max(open, 1e-3);
                clip(1 - d);

                half3 color = y < -0.08 * open ? _Upper.rgb : _Lower.rgb;
                if (d > 0.74) color = _Rim.rgb;

                half3 normal = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 light = SampleSH(normal) + sun.color * (sun.shadowAttenuation * saturate(dot(normal, sun.direction)));
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                    light += lamp.color * (lamp.distanceAttenuation * saturate(dot(normal, lamp.direction)));
                LIGHT_LOOP_END
            #endif
                return half4(MixFog(color * light, i.fog), _Strength);
            }
            ENDHLSL
        }
    }
}
