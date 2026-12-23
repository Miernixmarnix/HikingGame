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
        _Stars ("Stars", Range(0, 1)) = 0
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
            float _SkyBlend, _MountainHeight, _Seed, _Stars;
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

            // Whole numbers only: rounding errors here would show up as notches in the outline.
            float Hash(uint cell, uint seed)
            {
                uint n = cell * 747796405u + seed * 2891336453u + 1u;
                n = ((n >> ((n >> 28) + 4u)) ^ n) * 277803737u;
                return ((n >> 22) ^ n) / 4294967295.0;
            }

            // Straight lines between random heights: 'count' corners all the way around, ends meeting.
            float Ridge(float around, uint count, uint seed)
            {
                float x = frac(around) * count;
                uint cell = min((uint)x, count - 1u);
                return lerp(Hash(cell, seed), Hash((cell + 1u) % count, seed), saturate(x - cell));
            }

            float Outline(float around, uint seed)
            {
                return 0.1 + 0.4 * Ridge(around, 19u, seed) + 0.35 * Ridge(around, 47u, seed + 50u) + 0.15 * Ridge(around, 131u, seed + 120u);
            }

            half3 AddMountains(half3 color, float around, float up, float height, uint seed, half3 tint)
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

            // At most one small star in each little box of sky.
            float StarLight(float3 dir)
            {
                float3 p = dir * 45 + 100;
                uint3 cell = (uint3)floor(p);
                uint id = cell.x + cell.y * 211u + cell.z * 44521u;
                float brightness = Hash(id, 11u);
                float3 middle = 0.25 + 0.5 * float3(Hash(id, 12u), Hash(id, 13u), Hash(id, 14u));
                float size = lerp(0.05, 0.11, brightness * brightness);
                float shine = 1 - smoothstep(size * 0.4, size, length(frac(p) - middle));
                return shine * brightness * step(0.45, Hash(id, 15u));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = dir.y / max(length(dir.xz), 1e-4);

                half3 color = lerp(_SkyHorizon.rgb, _SkyTop.rgb, 1 - exp(-max(dir.y, 0) / _SkyBlend));

                color += _Stars * StarLight(dir) * smoothstep(0.05, 0.35, dir.y);

                // The sun sits wherever the scene's Directional Light points from.
                float toSun = saturate(dot(dir, normalize(_MainLightPosition.xyz)));
                color += _SunColor.rgb * (0.35 * pow(toSun, 60) + smoothstep(0.997, 0.9995, toSun));

                float around = atan2(dir.x, dir.z) / TWO_PI + 0.5;
                half3 farTint = lerp(_MountainColor.rgb, _FogColor.rgb, 0.45);
                color = AddMountains(color, around, up, _MountainHeight, (uint)_Seed, farTint);
                color = AddMountains(color, around, up, _MountainHeight * 0.6, (uint)_Seed + 300u, _MountainColor.rgb);

                // Everything below the horizon is fog, so a gap can never show an empty void.
                color = lerp(color, _FogColor.rgb, smoothstep(0.004, -0.004, up));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
