// The sky of Aruba at every hour: warm on the side of the sun, thin clouds very high up, a low line of hills, and the
// sun, the moon and the stars. ArubaDay sets all values.
Shader "Trailhead/Aruba Sky"
{
    Properties
    {
        _SkyTop ("Sky Top", Color) = (0.09, 0.4, 0.78, 1)
        _SkyMiddle ("Sky Middle", Color) = (0.38, 0.66, 0.88, 1)
        _SkyLow ("Horizon At The Sun", Color) = (0.72, 0.88, 0.94, 1)
        _SkyAway ("Horizon Opposite", Color) = (0.66, 0.84, 0.93, 1)
        _LowHeight ("Height Of The Horizon Colors", Range(0.2, 2)) = 1
        _Glow ("Glow Around The Sun", Color) = (1, 0.93, 0.78, 1)
        _FogColor ("Fog Color", Color) = (0.7, 0.79, 0.81, 1)
        _HillColor ("Hills", Color) = (0.45, 0.54, 0.5, 1)
        _HillHeight ("Hill Height", Range(0, 0.3)) = 0.05
        _WispLight ("Thin Clouds", Color) = (1, 0.98, 0.94, 1)
        _Wisps ("Thin Clouds Amount", Range(0, 1)) = 0.35
        _Seed ("Seed", Float) = 12
        _Stars ("Stars", Range(0, 1)) = 0
        [HideInInspector] _SunDirection ("Sun Direction", Vector) = (0, 1, 0, 0)
        [HideInInspector] _MoonDirection ("Moon Direction", Vector) = (0, -1, 0, 0)
        [HideInInspector] _MoonColor ("Moon Color", Color) = (0, 0, 0, 1)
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
            half4 _SkyTop, _SkyMiddle, _SkyLow, _SkyAway, _Glow, _FogColor, _HillColor, _WispLight, _MoonColor;
            float _HillHeight, _Wisps, _Seed, _Stars, _LowHeight;
            float4 _SunDirection, _MoonDirection;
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

            float Hash(uint cell, uint seed)
            {
                uint n = cell * 747796405u + seed * 2891336453u + 1u;
                n = ((n >> ((n >> 28) + 4u)) ^ n) * 277803737u;
                return ((n >> 22) ^ n) / 4294967295.0;
            }

            // Straight lines between random heights, all the way around.
            float Ridge(float around, uint count, uint seed)
            {
                float x = frac(around) * count;
                uint cell = min((uint)x, count - 1u);
                return lerp(Hash(cell, seed), Hash((cell + 1u) % count, seed), saturate(x - cell));
            }

            half3 AddHills(half3 color, float around, float up, float height, uint seed, half3 tint)
            {
                float top = (0.15 + 0.5 * Ridge(around, 17u, seed) + 0.35 * Ridge(around, 53u, seed + 50u)) * height;
                float edge = max(fwidth(up), 1e-4);
                half3 hill = lerp(_FogColor.rgb, tint, smoothstep(-height * 0.4, height * 0.7, up));
                return lerp(color, hill, smoothstep(-edge, edge, top - up));
            }

            float Noise(float2 p)
            {
                uint2 cell = (uint2)(int2)floor(p + 4096);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                #define AT(px, py) Hash((cell.x + px) + (cell.y + py) * 7919u, 3u)
                return lerp(lerp(AT(0u, 0u), AT(1u, 0u), f.x), lerp(AT(0u, 1u), AT(1u, 1u), f.x), f.y);
            }

            float StarLight(float3 dir)
            {
                float3 p = dir * 45 + 100;
                uint3 cell = (uint3)floor(p);
                uint id = cell.x + cell.y * 211u + cell.z * 44521u;
                float brightness = Hash(id, 11u);
                float3 middle = 0.25 + 0.5 * float3(Hash(id, 12u), Hash(id, 13u), Hash(id, 14u));
                float size = lerp(0.05, 0.11, brightness * brightness);
                return (1 - smoothstep(size * 0.4, size, length(frac(p) - middle))) * brightness * step(0.45, Hash(id, 15u));
            }

            half3 AddMoon(half3 color, float3 dir)
            {
                float3 moon = _MoonDirection.xyz;
                float toMoon = saturate(dot(dir, moon));
                color += _MoonColor.rgb * (0.05 * pow(toMoon, 40) + 0.1 * pow(toMoon, 600));
                float3 side = normalize(cross(float3(0, 1, 0), moon) + float3(1e-4, 0, 0));
                float2 p = float2(dot(dir, side), dot(dir, cross(moon, side))) / 0.04;
                float away = length(p), edge = max(fwidth(away), 1e-3);
                float spots = step(length(p - float2(-0.3, 0.25)), 0.32) + step(length(p - float2(0.35, 0.05)), 0.2) + step(length(p - float2(-0.05, -0.45)), 0.24);
                float disc = (1 - smoothstep(1 - edge, 1 + edge, away)) * step(0.5, toMoon);
                return lerp(color, _MoonColor.rgb * (1 - 0.16 * saturate(spots)), disc * saturate(_MoonColor.b));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = dir.y / max(length(dir.xz), 1e-4), high = max(dir.y, 0);
                float3 sun = _SunDirection.xyz;
                float toSun = saturate(dot(dir, sun));
                float side = dot(normalize(dir.xz + 1e-5), normalize(sun.xz + 1e-5)) * 0.5 + 0.5;

                half3 low = lerp(_SkyAway.rgb, _SkyLow.rgb, smoothstep(0.35, 1, side));
                half3 color = lerp(low, _SkyMiddle.rgb, 1 - exp(-high / (lerp(0.09, 0.17, side) * _LowHeight)));
                color = lerp(color, _SkyTop.rgb, 1 - exp(-high * high / 0.16));
                color += _Stars * StarLight(dir) * smoothstep(0.05, 0.35, dir.y);

                // A few wide, soft veils very high up. The side towards the sun is lit from below when it stands low.
                float2 flat = dir.xz / (high + 0.3) + _Time.y * float2(0.0006, 0.0003);
                flat += 0.35 * float2(Noise(flat * 1.3 + 11), Noise(flat * 1.3 + 31));
                float2 streak = float2(dot(flat, float2(0.88, 0.47)) * 0.7, dot(flat, float2(-0.47, 0.88)) * 1.5);
                float thin = Noise(streak * 1.3) * 0.6 + Noise(streak * 2.9 + 7) * 0.3 + Noise(streak * 6.3 + 3) * 0.1;
                thin = smoothstep(0.46, 0.82, thin) * smoothstep(0.03, 0.2, dir.y) * smoothstep(0.98, 0.7, dir.y) * _Wisps;
                color = lerp(color, lerp(lerp(_SkyMiddle.rgb, _WispLight.rgb, 0.65), _WispLight.rgb * 1.15, pow(toSun, 3)), thin * 0.75);

                // The sun with a wide and a narrow glow.
                float seen = smoothstep(-0.12, 0.02, sun.y);
                color += _Glow.rgb * seen * (0.16 * pow(toSun, 7) + 0.35 * pow(toSun, 60) + 0.5 * pow(toSun, 700));
                color = lerp(color, _Glow.rgb * 1.6 + 0.9, seen * smoothstep(0.99845, 0.99895, toSun));
                color = AddMoon(color, dir);

                float around = atan2(dir.x, dir.z) / TWO_PI + 0.5;
                half3 far = lerp(_HillColor.rgb, low, 0.4);
                color = AddHills(color, around, up, _HillHeight, (uint)_Seed, far);
                color = AddHills(color, around, up, _HillHeight * 0.55, (uint)_Seed + 300u, _HillColor.rgb);
                color = lerp(color, _FogColor.rgb, smoothstep(0.004, -0.004, up));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
