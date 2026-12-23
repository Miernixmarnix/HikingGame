// Sky with two layers of low-poly mountains painted into it. They are infinitely far away, so the
// player can never get closer to them. All values come from the DistantScenery object in the scene.
Shader "Trailhead/Mountain Sky"
{
    Properties
    {
        _SkyTop ("Sky Top", Color) = (0.3, 0.36, 0.42, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.7, 0.62, 0.36, 1)
        _SkyBlend ("Horizon Glow Height", Range(0.02, 1)) = 0.25
        _SunColor ("Sun Color", Color) = (1, 0.85, 0.65, 1)
        _FogColor ("Fog Color", Color) = (0.42, 0.478, 0.627, 1)
        _MountainColor ("Mountain Color", Color) = (0.25, 0.3, 0.42, 1)
        _MountainHeight ("Mountain Height", Range(0, 0.5)) = 0.14
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _SkyTop, _SkyHorizon, _SunColor, _FogColor, _MountainColor;
            float _SkyBlend, _MountainHeight, _Seed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float n) { return frac(sin(n * 12.9898 + 4.137) * 43758.5453); }

            // Straight lines between random heights: 'count' corners all the way around, ends meeting.
            float Ridge(float around, float count, float seed)
            {
                float x = frac(around) * count;
                float cell = floor(x);
                float next = fmod(cell + 1, count);
                return lerp(Hash(cell + seed), Hash(next + seed), x - cell);
            }

            float Outline(float around, float seed)
            {
                return 0.15 + 0.5 * Ridge(around, 17, seed) + 0.25 * Ridge(around, 41, seed + 50) + 0.1 * Ridge(around, 113, seed + 120);
            }

            half3 AddMountains(half3 color, float around, float up, float height, float seed, half3 tint)
            {
                float top = Outline(around, seed) * height;
                float edge = max(fwidth(up), 1e-4);
                float inside = smoothstep(-edge, edge, top - up);

                // Slanted light and dark faces below the peaks.
                float slanted = around + (top - up) * 0.12;
                float face = Outline(slanted + 0.004, seed) - Outline(slanted - 0.004, seed);
                half3 rock = tint * (face > 0 ? 1.1 : 0.88);

                // The foot of the mountains disappears into the fog.
                rock = lerp(_FogColor.rgb, rock, smoothstep(0, height * 0.6, up));
                return lerp(color, rock, inside);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = dir.y / max(length(dir.xz), 1e-4);

                half3 color = lerp(_SkyHorizon.rgb, _SkyTop.rgb, 1 - exp(-max(dir.y, 0) / _SkyBlend));

                // The sun sits wherever the scene's Directional Light points from.
                float toSun = saturate(dot(dir, normalize(_MainLightPosition.xyz)));
                color += _SunColor.rgb * (0.35 * pow(toSun, 60) + smoothstep(0.9985, 0.9992, toSun));

                float around = atan2(dir.x, dir.z) / TWO_PI + 0.5;
                half3 farTint = lerp(_MountainColor.rgb, _FogColor.rgb, 0.45);
                color = AddMountains(color, around, up, _MountainHeight, _Seed, farTint);
                color = AddMountains(color, around, up, _MountainHeight * 0.6, _Seed + 300, _MountainColor.rgb);

                // Everything below the horizon is fog, so a gap can never show an empty void.
                color = lerp(color, _FogColor.rgb, smoothstep(0.004, -0.004, up));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
