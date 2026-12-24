// Thin raindrops around the camera. One small mesh: every drop is a flat diamond that falls by itself
// here, inside a box that follows the camera. The Rain script says how much of it is visible.
Shader "Trailhead/Rain"
{
    Properties
    {
        _Color ("Color", Color) = (0.86, 0.92, 1, 0.55)
        _Box ("Size Of The Area (xyz)", Vector) = (18, 12, 18, 0)
        _Fall ("Falling (xyz, m/s)", Vector) = (1.3, -11, 0.8, 0)
        _Length ("Length", Float) = 0.6
        _Width ("Width", Float) = 0.02
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _Box, _Fall;
            float _Length, _Width;
            CBUFFER_END
            float _RainAmount, _RainTime;

            // positionOS = where the drop is in the box, from 0 to 1. corner = across and along. extra = its number (0 to 1), speed.
            struct Attributes { float3 positionOS : POSITION; float2 corner : TEXCOORD0; float2 extra : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 eye = GetCameraPositionWS();
                float3 fall = _Fall.xyz * v.extra.y;
                float3 p = frac(v.positionOS + (fall * _RainTime - eye) / _Box.xyz) - 0.5;
                float edge = max(abs(p.x), abs(p.z)) * 2;
                float3 world = eye + p * _Box.xyz;

                float3 axis = normalize(fall), toCamera = eye - world;
                float away = length(toCamera);
                float width = max(_Width, away * 0.0011); // never thinner than about a pixel, or it flickers
                float3 side = normalize(cross(axis, toCamera) + float3(1e-4, 0, 0));
                world += side * v.corner.x * width * 0.5 - axis * v.corner.y * _Length * lerp(0.75, 1.25, v.extra.x);

                // Drops come and go one by one. None right in front of the eyes, and none pop up far away.
                float visible = saturate((_RainAmount - v.extra.x) * 12) * smoothstep(0.9, 2.6, away) * smoothstep(1, 0.75, edge) * (_Width / width * 0.5 + 0.5);
                o.positionCS = visible > 0.001 ? TransformWorldToHClip(world) : float4(2, 2, 2, 1);
                Light sun = GetMainLight();
                half3 light = SampleSH(half3(0, 1, 0)) * 1.3 + sun.color * 0.2 + 0.03;
                o.color = half4(_Color.rgb * min(light, 1.1), _Color.a * visible);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(MixFog(i.color.rgb, i.fog), i.color.a); }
            ENDHLSL
        }
    }
}
