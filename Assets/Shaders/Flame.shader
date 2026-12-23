// A small low-poly flame that glows by itself: pale yellow inside, orange at the tip.
Shader "Trailhead/Flame"
{
    Properties
    {
        _Foot ("Color At The Wick", Color) = (0.45, 0.35, 0.9, 1)
        [HDR] _Body ("Color In The Middle", Color) = (3.2, 2.2, 0.9, 1)
        [HDR] _Tip ("Color At The Tip", Color) = (2.6, 0.75, 0.12, 1)
        _Height ("Height", Float) = 0.145
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Foot, _Body, _Tip;
        float _Height;
        CBUFFER_END

        float3 Flicker(float3 p, out float up)
        {
            up = saturate(p.y / _Height);
            float t = _Time.y;
            p.x += up * up * 0.014 * (sin(t * 9 + up * 5) + 0.6 * sin(t * 17.3 + up * 9));
            p.z += up * up * 0.010 * sin(t * 12.1 + up * 6 + 1);
            return TransformObjectToWorld(p);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; half up : TEXCOORD0; half3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };
            Varyings vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                float up;
                o.positionWS = Flicker(position, up);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.up = up;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 color = lerp(_Foot.rgb, _Body.rgb, smoothstep(0.02, 0.25, i.up));
                color = lerp(color, _Tip.rgb, smoothstep(0.35, 0.95, i.up));
                // The sides are more orange than the middle, facet by facet.
                half facing = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                return half4(lerp(_Tip.rgb, color, 0.45 + 0.55 * facing), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float3 position : POSITION) : SV_POSITION { float up; return TransformWorldToHClip(Flicker(position, up)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
