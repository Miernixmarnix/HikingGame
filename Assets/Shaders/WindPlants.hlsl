// Bends a whole tree or plant before the normal Lit shader draws it. The foot stands still.
#ifndef TRAILHEAD_WIND_PLANTS_INCLUDED
#define TRAILHEAD_WIND_PLANTS_INCLUDED

#include "Wind.hlsl"

float3 SwayInWind(float3 positionOS)
{
    float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
#if defined(SHADEROPTIONS_CAMERA_RELATIVE_RENDERING) && SHADEROPTIONS_CAMERA_RELATIVE_RENDERING
    origin += _WorldSpaceCameraPos;
#endif
    float3 p = TransformObjectToWorld(positionOS);
    float height = p.y - origin.y;
    float phase = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453) * TWO_PI;

#ifdef _SMALL_PLANT
    float bend = 0.13 * pow(saturate(height / 1.1), 1.5);
    float3 move = WindOffset(origin.xz, phase, bend, 1.3);
    float flutter = 0.018 * saturate(height * 1.5);
#else
    // Hardly anything below two meters: that is the trunk.
    float bend = 0.0105 * pow(max(height - 1.2, 0), 1.6);
    float3 move = WindOffset(origin.xz, phase, bend, 0.75);
    float flutter = 0.035 * saturate((height - 2.5) / 3);
#endif

    // Branches also move a little on their own.
    float time = _Time.y * _TrailheadWind.w;
    float3 q = p * 1.1;
    move += flutter * _TrailheadWind.z * float3(sin(time * 2.3 + q.y + q.z + phase), 0.6 * sin(time * 1.9 + q.x + q.z), sin(time * 2.1 + q.x + q.y));

    // Along a curve instead of straight sideways, so the tree doesn't get longer.
    move.y -= 0.5 * dot(move.xz, move.xz) / max(height, 0.5);
    return TransformWorldToObject(p + move);
}

#endif
