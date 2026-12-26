// The ground of Aruba. Between the plants it has the flat colors of the low-poly style. Where people walk and drive it is
// sand and gravel: soft shapes, small grains and little stones, with a crumbled edge. The mesh says where that is:
//   uv     = the flat color, as a place in the picture of all colors
//   color  = the color of the sand, a = how much loose gravel lies there
//   uv2    = how much path this is: above 0.5 is path
Shader "Trailhead/Aruba Ground"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Colors", 2D) = "white" {}
        [NoScaleOffset] _Grain ("Grain (r = sand, g = stones, b = kind of stone, a = patches)", 2D) = "gray" {}
        [NoScaleOffset] _GrainNormal ("Relief of the grain", 2D) = "bump" {}
        _GrainSize ("Meters per picture", Float) = 1.7
        _Sand ("Strength of the sand", Range(0, 1)) = 0.34
        _Relief ("Strength of the relief", Range(0, 2)) = 0.8
        _StoneLight ("Light stones", Color) = (0.8, 0.75, 0.67, 1)
        _StoneDark ("Dark stones", Color) = (0.45, 0.4, 0.36, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            TEXTURE2D(_GrainNormal);
            CBUFFER_START(UnityPerMaterial)
            float _GrainSize, _Sand, _Relief;
            half4 _StoneLight, _StoneDark;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 path : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                nointerpolation float2 uv : TEXCOORD3; // one color for the whole triangle
                float2 pathAndFog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = v.uv;
                o.pathAndFog = float2(v.path.x, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 at = i.positionWS.xz / _GrainSize;
                half4 fine = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, at);
                // The same picture again, larger and turned, so nobody sees it repeat.
                half4 wide = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, float2(at.x * 0.8 - at.y * 0.6, at.x * 0.6 + at.y * 0.8) * 0.23 + 0.37);
                half3 relief = SAMPLE_TEXTURE2D(_GrainNormal, sampler_Grain, at).xyz * 2 - 1;

                // The edge of the path crumbles away into the ground beside it.
                half path = smoothstep(0.44, 0.56, i.pathAndFog.x + (wide.a - 0.5) * 0.5 + (fine.a - 0.5) * 0.3 + (fine.g - 0.4) * 0.12);

                half3 sand = i.color.rgb * (1 + (fine.r - 0.5) * 2 * _Sand) * (1 + (wide.a - 0.5) * 0.3) * (1 + (wide.r - 0.5) * 0.25);
                half loose = saturate(i.color.a + (wide.a - 0.5) * 1.1 + (fine.a - 0.5) * 0.5);
                half stones = smoothstep(0.14, 0.3, fine.g - (1 - loose) * 0.62);
                half3 stone = lerp(_StoneDark.rgb, _StoneLight.rgb, fine.b) * lerp(1, i.color.rgb * 1.5, 0.45);
                sand = lerp(sand, stone * (0.75 + 0.4 * fine.g), stones);

                half3 flatColor = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, 0).rgb;
                // Beside the path the ground is sandy too, and its edges are worn off.
                half near = smoothstep(0.02, 0.45, i.pathAndFog.x);
                flatColor = lerp(flatColor, i.color.rgb * 0.86, near * 0.65);
                flatColor *= 1 + (fine.r - 0.5) * 0.7 * _Sand + (wide.a - 0.5) * 0.12;

                half3 flatNormal = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                if (flatNormal.y < 0) flatNormal = -flatNormal;
                half3 smoothNormal = normalize(normalize(i.normalWS) + half3(relief.x, 0, relief.y) * _Relief * (0.35 + stones));

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(flatColor, sand, path);
                surface.smoothness = 0.05;
                surface.occlusion = 1;
                surface.alpha = 1;

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normalize(lerp(flatNormal, smoothNormal, max(path, near * 0.7)));
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.pathAndFog.y;
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = 1;

                half4 color = UniversalFragmentPBR(input, surface);
                color.rgb = MixFog(color.rgb, InitializeInputDataFog(float4(i.positionWS, 1), i.pathAndFog.y));
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}
