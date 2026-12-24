// The cartoony blobs that insects leave behind, and the drops that fly off them. Many are drawn at once,
// on top of the ground and before the fog. See Splats.cs.
Shader "Trailhead/Splat"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+41" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            UNITY_INSTANCING_BUFFER_START(PerSplat)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)  // a = how visible
            UNITY_INSTANCING_BUFFER_END(PerSplat)

            struct Attributes
            {
                float3 position : POSITION;
                half3 normal : NORMAL;
                half4 color : COLOR;    // r = brightness
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normal);
                half4 tint = UNITY_ACCESS_INSTANCED_PROP(PerSplat, _Tint);
                o.color = half4(tint.rgb * v.color.r, tint.a);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 normal = normalize(i.normalWS), toEye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 shade = sun.color * sun.shadowAttenuation, around = SampleSH(normal);
                half3 light = around + shade * saturate(dot(normal, sun.direction));
                half3 shine = (shade + 0.5 * around) * pow(saturate(dot(normal, normalize(sun.direction + toEye))), 18);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                    half3 glow = lamp.color * lamp.distanceAttenuation;
                    light += glow * saturate(dot(normal, lamp.direction));
                    shine += glow * pow(saturate(dot(normal, normalize(lamp.direction + toEye))), 18);
                LIGHT_LOOP_END
            #endif
                return half4(MixFog(i.color.rgb * light + shine * 0.35, i.fog), i.color.a);
            }
            ENDHLSL
        }
    }
}
