// Soft beams of sunlight between the trees. Cheap: one mesh of flat strips that turn towards the
// camera, without any real volumetric light. DayMoodSetup makes the mesh and sets the values.
Shader "Trailhead/Light Shaft"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.8, 0.5, 1)
        _Strength ("Strength", Range(0, 1)) = 0.2
        _FadeNear ("Invisible Nearer Than", Float) = 2.5
        _FadeFar ("Gone Beyond", Float) = 75
        [HideInInspector] _Toward ("To The Sun (w = 1: the beams follow it)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Strength, _FadeNear, _FadeFar;
            float4 _Toward;
            CBUFFER_END

            // Beams that follow the sun begin at their foot on the ground; then normal.x is their length.
            // normal = direction of the beam, uv = across and along, uv2 = half width and a random number.
            struct Attributes { float4 positionOS : POSITION; float3 axis : NORMAL; float2 uv : TEXCOORD0; float2 extra : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float depth : TEXCOORD1; half light : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 middle = TransformObjectToWorld(v.positionOS.xyz);
                float3 axis = _Toward.xyz;
                if (_Toward.w > 0.5) middle += axis * (v.axis.x * v.uv.y);
                else axis = TransformObjectToWorldDir(v.axis);
                float3 toCamera = GetCameraPositionWS() - middle;
                float3 side = normalize(cross(axis, toCamera) + float3(1e-4, 0, 0));
                float3 world = middle + side * (v.uv.x * 2 - 1) * v.extra.x;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = float3(v.uv, v.extra.y);
                o.depth = -TransformWorldToView(world).z;

                // Beams light up most when looking towards the sun, and slowly come and go.
                float against = saturate(dot(normalize(-toCamera), axis) * 0.5 + 0.5);
                float breathe = 0.75 + 0.25 * sin(_Time.y * 0.35 + v.extra.y * 40);
                o.light = lerp(0.4, 1, against) * breathe;
                // Seen from its end a beam would be a blob.
                if (_Toward.w > 0.5) o.light *= smoothstep(0.12, 0.42, length(cross(axis, normalize(toCamera))));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float across = 1 - abs(i.uv.x * 2 - 1);
                float along = smoothstep(0, 0.25, i.uv.y) * smoothstep(1, 0.45, i.uv.y);
                float scene = LinearEyeDepth(SampleSceneDepth(i.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((scene - i.depth) / 1.2);
                float distanceFade = smoothstep(_FadeNear, _FadeNear * 3, i.depth) * smoothstep(_FadeFar, _FadeFar * 0.5, i.depth);
                float light = smoothstep(0, 1, across) * along * soft * distanceFade * i.light * _Strength;
                return half4(_Color.rgb * light, 0);
            }
            ENDHLSL
        }
    }
}
