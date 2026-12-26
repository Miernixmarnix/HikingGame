// Low-poly clouds: flat faces, bright where the sun is and soft below, with a shining edge in front of a low sun. Fog
// doesn't cover them. ArubaDay sets the colors of the hour.
Shader "Trailhead/Aruba Cloud"
{
    Properties
    {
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
            half _HazeAmount;
            CBUFFER_END
            half4 _ArubaCloudLight, _ArubaCloudShade, _ArubaCloudHaze;
            float4 _ArubaCloudSun; // w = how low and red it stands

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                half light = saturate(dot(normal, _ArubaCloudSun.xyz) * 0.55 + normal.y * 0.25 * (1 - _ArubaCloudSun.w) + 0.4);
                o.color = lerp(lerp(_ArubaCloudShade.rgb, _ArubaCloudLight.rgb, light), _ArubaCloudHaze.rgb, _HazeAmount);
                float3 view = normalize(TransformObjectToWorld(v.positionOS.xyz) - _WorldSpaceCameraPos);
                half edge = pow(1 - saturate(abs(dot(normal, view))), 2) * pow(saturate(dot(view, _ArubaCloudSun.xyz)), 4);
                o.color += _ArubaCloudLight.rgb * edge * _ArubaCloudSun.w * 0.8;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(i.color * 1.25, 1); } // a little brighter than white, like in the sun
            ENDHLSL
        }
    }
}
