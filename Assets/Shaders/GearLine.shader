// Paint on the ground: dull, worn at the edges, and lit like the ground around it. It has no light of its own.
// See GearLine.cs: uv.x goes from side to side, and uv.y is in meters along the line.
Shader "Trailhead/Gear Line"
{
    Properties
    {
        _Color ("Color", Color) = (0.369, 0.651, 0.431, 1)
        _Drawn ("Meters Drawn", Float) = 100
        _Length ("Whole Length", Float) = 100
        _Strength ("Strength", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+30" }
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
            half4 _Color;
            float _Drawn, _Length;
            half _Strength;
            CBUFFER_END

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

            float Random(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Random(i), Random(i + float2(1, 0)), f.x), lerp(Random(i + float2(0, 1)), Random(i + 1), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 place = i.positionWS.xz;
                float wear = Noise(place * 9) * 0.6 + Noise(place * 27) * 0.4;
                // Uneven edges, and round ends.
                float ends = saturate(min(i.uv.y, min(_Drawn, _Length) - i.uv.y) / 0.12);
                float edge = (0.72 + 0.28 * wear) * sqrt(ends * (2 - ends));
                float soft = max(fwidth(i.uv.x), 0.12);
                half paint = saturate((edge - abs(i.uv.x)) / soft + 0.5) * step(0.001, ends);
                // The gravel shows through here and there. From far away that is too small to see.
                half gaps = lerp(0.93, 0.7 + 0.3 * smoothstep(0.25, 0.6, Noise(place * 38)), saturate(1.4 - fwidth(place.x) * 38));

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
                // The light at dawn is so violet that green would look blue. This keeps how bright it is, and most of the paint's color.
                light = lerp(light, Luminance(light), 0.75) * 1.45;
                half3 color = _Color.rgb * (0.94 + 0.12 * wear);
                return half4(MixFog(color * light, i.fog), paint * gaps * _Strength);
            }
            ENDHLSL
        }
    }
}
