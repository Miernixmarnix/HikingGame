// Bends a whole tree or plant before the normal Lit shader draws it. The foot stands still.
#ifndef TRAILHEAD_WIND_PLANTS_INCLUDED
#define TRAILHEAD_WIND_PLANTS_INCLUDED

#include "Wind.hlsl"

// Trees that the knife just hit (see WoodShake.cs): x and z of the foot, and how far it leans now.
float4 _TrailheadShakes[4];
float _TrailheadShakeCount;

// foot: where the plant stands in the world, for models that are many plants in one.
float3 SwayInWind(float3 positionOS, float2 uv, float3 foot)
{
#ifdef _MERGED
    float3 origin = foot;
#else
    float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
#if defined(SHADEROPTIONS_CAMERA_RELATIVE_RENDERING) && SHADEROPTIONS_CAMERA_RELATIVE_RENDERING
    origin += _WorldSpaceCameraPos;
#endif
#endif
    float3 p = TransformObjectToWorld(positionOS);
#ifdef _MERGED
    float2 fromTrunk = p.xz - origin.xz;
#else
    float2 fromTrunk = positionOS.xz;
#endif
    float height = p.y - origin.y;
    float phase = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453) * TWO_PI;

#ifdef _SMALL_PLANT
    float bend = 0.13 * pow(saturate(height / 1.1), 1.5);
    float3 move = WindOffset(origin.xz, phase, bend, 1.3);
    float flutter = 0.018 * saturate(height * 1.5);
#elif defined(_STIFF)
    height *= 2.2; // as in the low trees below
    float3 move = 0;
    float flutter = 0;
#else
#ifdef _LOW_TREE
    height *= 2.2; // a tree of four meters bends like one of nine in the forest
#endif
    // The trunk stands still up to five meters, and so do the ants on it. It is told apart from the
    // crown by its color in the palette texture (bark, birch bark and its dark bands).
    float2 swatch = floor(uv * 4);
    bool trunk = (all(swatch == float2(3, 2)) || all(swatch == float2(2, 1)) || all(swatch == float2(3, 1)))
        && (length(fromTrunk) < 0.65 || frac(uv.x * 4) > 0.65); // the thick trunk of the big oaks is marked in its uv
    float bend = 0.0105 * pow(max(height - (trunk ? 5 : 1.8), 0), 1.6);
    float3 move = WindOffset(origin.xz, phase, bend, 0.75);
    float flutter = trunk ? 0 : 0.035 * saturate((height - 2.5) / 3);
#endif

    // Branches also move a little on their own.
    float time = _Time.y * _TrailheadWind.w;
    float3 q = p * 1.1;
    move += flutter * _TrailheadWind.z * float3(sin(time * 2.3 + q.y + q.z + phase), 0.6 * sin(time * 1.9 + q.x + q.z), sin(time * 2.1 + q.x + q.y));

#ifndef _SMALL_PLANT
    for (int i = 0; i < (int)_TrailheadShakeCount; i++)
    {
        float2 away = _TrailheadShakes[i].xy - origin.xz;
        if (dot(away, away) < 0.0025) move.xz += _TrailheadShakes[i].zw * (max(height, 0) * (0.6 + 0.06 * max(height, 0)));
    }
#endif

    // Along a curve instead of straight sideways, so the tree doesn't get longer.
    move.y -= 0.5 * dot(move.xz, move.xz) / max(height, 0.5);
    return TransformWorldToObject(p + move);
}

#endif
