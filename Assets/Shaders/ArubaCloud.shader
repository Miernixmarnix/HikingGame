// Low-poly clouds: flat faces, bright where the sun is and soft blue-grey below. Fog doesn't cover them.
Shader "Trailhead/Aruba Cloud"
{
    Properties
    {
        _Light ("Sunny Side", Color) = (1, 0.98, 0.94, 1)
        _Shade ("Underside", Color) = (0.82, 0.87, 0.93, 1)
        _Haze ("Haze", Color) = (0.72, 0.84, 0.92, 1)
        _HazeAmount ("Haze Amount", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+400" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Light, _Shade, _Haze;
            half _HazeAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                half light = saturate(dot(normal, _MainLightPosition.xyz) * 0.55 + normal.y * 0.25 + 0.4);
                o.color = lerp(lerp(_Shade.rgb, _Light.rgb, light), _Haze.rgb, _HazeAmount);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(i.color * 1.25, 1); } // a little brighter than white, like in the sun
            ENDHLSL
        }
    }
}
