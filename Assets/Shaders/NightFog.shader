// Thick fog that hangs in the air and drifts, for the night scene. It walks along the line of sight
// from the camera to whatever is there and adds up the fog on the way, lit by the moon where no tree
// blocks it. It covers the whole screen, wherever its object stands.
//
// The color comes from DistantScenery, like the normal fog. Trailhead > Setup Night Mood makes it.
Shader "Trailhead/Night Fog"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise", 3D) = "gray" {}
        _Density ("Thickness", Range(0, 0.15)) = 0.03
        _Patchiness ("Patchiness", Range(0, 1)) = 0.7
        _PatchSize ("Patch Size", Range(5, 80)) = 26
        _Ceiling ("Height Above The Eyes", Range(1, 60)) = 14
        _Moonlight ("Moonlight In The Fog", Range(0, 3)) = 0.8
        _Drift ("Drift (m/s)", Vector) = (0.55, 0.04, 0.3, 0)
        _Bands ("Posterize (0 = off)", Range(0, 40)) = 0
        _Reach ("Reach", Range(20, 150)) = 70
        _Steps ("Steps (fewer = faster, for thin haze)", Range(4, 18)) = 18
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-100" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One SrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
            float4 _Drift;
            float _Density, _Patchiness, _PatchSize, _Ceiling, _Moonlight, _Bands, _Reach, _Steps;
            CBUFFER_END

            // The lighter in the player's hand (see Lighter.cs). w = strength, 0 when it is closed.
            float4 _TrailheadFlame;
            half4 _TrailheadFlameColor;

            struct Varyings { float4 positionCS : SV_POSITION; };

            // The mesh is one triangle that is always larger than the screen.
            Varyings vert(float3 position : POSITION)
            {
                Varyings o;
                o.positionCS = float4(position.xy, UNITY_NEAR_CLIP_VALUE, 1);
                return o;
            }

            float Thickness(float3 p)
            {
                float3 q = (p - _Drift.xyz * _Time.y) / _PatchSize;
                float noise = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, q, 0).r * 0.65 + SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, q * 2.7 + 0.37, 0).r * 0.35;
                float patches = lerp(1, smoothstep(0.32, 0.68, noise) * 2, _Patchiness);
                float above = max(p.y - _WorldSpaceCameraPos.y, 0);
                return _Density * patches * exp(-above / _Ceiling);
            }

            // All light of the flame that the fog scatters towards the eye on the way.
            float FlameGlow(float3 ray, float distance)
            {
                float3 toFlame = _TrailheadFlame.xyz - _WorldSpaceCameraPos;
                float nearest = dot(toFlame, ray);
                float aside = sqrt(max(dot(toFlame, toFlame) - nearest * nearest, 0) + 0.05);
                return (atan((distance - nearest) / aside) + atan(nearest / aside)) / aside;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float3 target = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
                float3 ray = target - _WorldSpaceCameraPos;
                float distance = length(ray);
                ray /= distance;

                // Every pixel starts a bit further along, which turns stripes into fine grain.
                float stride = min(distance, _Reach) / _Steps;
                float along = stride * InterleavedGradientNoise(i.positionCS.xy, 0);

                float towardMoon = saturate(dot(ray, _MainLightPosition.xyz));
                half3 moon = _MainLightColor.rgb * _Moonlight * (0.12 + 0.9 * pow(towardMoon, 6));

                half3 light = 0;
                float clear = 1;
                for (int s = 0; s < (int)_Steps; s++)
                {
                    float3 p = _WorldSpaceCameraPos + ray * along;
                    float passes = exp(-Thickness(p) * stride);
                    half lit = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                    light += (unity_FogColor.rgb + moon * lit) * (clear * (1 - passes));
                    clear *= passes;
                    along += stride;
                }

                if (_Bands > 0.5)
                {
                    float fogged = 1 - clear;
                    float banded = floor(fogged * _Bands + InterleavedGradientNoise(i.positionCS.xy, 7)) / _Bands;
                    light *= banded / max(fogged, 1e-4);
                    clear = 1 - banded;
                }
                if (_TrailheadFlame.w > 0) light += _TrailheadFlameColor.rgb * (_TrailheadFlame.w * _Density * FlameGlow(ray, distance));
                return half4(light, clear);
            }
            ENDHLSL
        }
    }
}
