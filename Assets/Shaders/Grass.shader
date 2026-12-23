// Low-poly grass that bends in the wind. Every blade is two triangles. The Grass object in the scene
// builds the meshes; blades shrink away one by one towards the end of its view distance.
Shader "Trailhead/Grass"
{
    Properties
    {
        _BaseTint ("Color At The Ground", Color) = (0.8, 0.82, 0.78, 1)
        _TipTint ("Color At The Tip", Color) = (1.22, 1.2, 1.05, 1)
        _Facets ("Light And Dark Sides", Range(0, 1)) = 0.38
        _Bend ("How Far It Bends", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Wind.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _BaseTint, _TipTint;
        float _Facets, _Bend;
        CBUFFER_END
        float4 _GrassView;      // x = where blades start to disappear, y = where the last one is gone, z = height

        struct Attributes
        {
            float3 positionOS : POSITION;
            half3 normalOS : NORMAL;
            half4 color : COLOR;            // a = different for every blade
            float4 blade : TEXCOORD0;       // xyz = from the foot to this corner, w = 0 at the foot, 1 at the tip
        };

        float3 BladePosition(Attributes v)
        {
            float3 foot = v.positionOS;
            float away = distance(foot, _WorldSpaceCameraPos);
            float gone = lerp(_GrassView.x, _GrassView.y, v.color.a);
            float size = saturate((gone - away) * 0.3) * _GrassView.z;

            float3 p = foot + v.blade.xyz * size;
            float bend = v.blade.w * v.blade.w * v.blade.y * size * _Bend * 0.9;
            float3 move = WindOffset(foot.xz, v.color.a * 2.5 + foot.x * 0.7 + foot.z * 0.5, bend, 1.5);
            move.y = -0.5 * dot(move.xz, move.xz) / max(v.blade.y * size, 0.1);
            return p + move;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;    // a = fog
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = BladePosition(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = v.normalOS;
                o.color.rgb = SRGBToLinear(v.color.rgb) * lerp(_BaseTint.rgb, _TipTint.rgb, v.blade.w);
                o.color.a = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Mostly lit like the ground it stands on, with a flat lighter or darker side.
                half3 facet = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                facet *= sign(facet.y + 1e-4);
                half3 normal = normalize(lerp(normalize(i.normalWS), facet, _Facets));

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = normal;
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half occlusion = SampleAmbientOcclusion(input.normalizedScreenSpaceUV);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 light = SampleSH(normal) * lerp(1, occlusion, 0.5);
                light += sun.color * (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = input;
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                    light += lamp.color * (lamp.distanceAttenuation * saturate(dot(normal, lamp.direction)));
                LIGHT_LOOP_END
                #endif

                return half4(MixFog(i.color.rgb * light, i.color.a), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes v) : SV_POSITION { return TransformWorldToHClip(BladePosition(v)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(BladePosition(v));
                o.normalWS = v.normalOS;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
