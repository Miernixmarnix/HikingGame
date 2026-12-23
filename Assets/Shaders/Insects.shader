// The small insects. One mesh per kind, drawn many times. The legs walk and the wings flap here, from
// two numbers per insect that the Insects script sends along.
Shader "Trailhead/Insects"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        UNITY_INSTANCING_BUFFER_START(PerInsect)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Pose)  // x = steps walked, y = wing angle, z = wing covers open
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(PerInsect)

        struct Attributes
        {
            float3 positionOS : POSITION;
            half3 normalOS : NORMAL;
            half4 color : COLOR;        // a = shine
            float4 part : TEXCOORD0;    // x = 0 body, 1 leg, 2 wing, 3 wing cover; y = side; z = how far along the leg; w = step phase
            float3 hinge : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 PosedPosition(Attributes v)
        {
            float4 pose = UNITY_ACCESS_INSTANCED_PROP(PerInsect, _Pose);
            float3 p = v.positionOS, d = p - v.hinge;
            float s, c;
            if (v.part.x > 2.5)
            {
                sincos(v.part.y * pose.z * -0.95, s, c);
                p = v.hinge + float3(d.x * c + d.z * s, d.y + pose.z * 0.45 * length(d.xz), d.z * c - d.x * s);
            }
            else if (v.part.x > 1.5)
            {
                sincos(v.part.y * pose.y, s, c);
                p = v.hinge + float3(d.x * c - d.y * s, d.x * s + d.y * c, d.z) * pose.z;
            }
            else if (v.part.x > 0.5)
            {
                sincos(pose.x + v.part.w, s, c);
                p.z += s * 0.11 * v.part.z;
                p.y += max(0, c) * 0.09 * v.part.z;
            }
            return TransformObjectToWorld(p);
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = PosedPosition(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = half4(SRGBToLinear(v.color.rgb) * UNITY_ACCESS_INSTANCED_PROP(PerInsect, _Tint).rgb, v.color.a);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 normal = normalize(front ? i.normalWS : -i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 shade = sun.color * sun.shadowAttenuation;
                half3 light = SampleSH(normal) + shade * saturate(dot(normal, sun.direction));
                half3 halfway = normalize(sun.direction + GetWorldSpaceNormalizeViewDir(i.positionWS));
                half3 shine = (shade + 0.35 * SampleSH(normal)) * (i.color.a * pow(saturate(dot(normal, halfway)), 24));
                return half4(MixFog(i.color.rgb * light + shine, i.fog), 1);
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
            float4 vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformWorldToHClip(PosedPosition(v)); }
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
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionCS = TransformWorldToHClip(PosedPosition(v));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
