// The wind that moves the grass, the trees and the small plants. The Wind object in the scene sets
// the direction and the strength, so everything moves together.
#ifndef TRAILHEAD_WIND_INCLUDED
#define TRAILHEAD_WIND_INCLUDED

float4 _TrailheadWind;      // xy = direction (x, z), z = strength, w = speed

// Gusts roll over the land in the direction of the wind: 0 = calm, 1 = the height of a gust.
float WindGust(float2 place)
{
    float2 wind = _TrailheadWind.xy;
    float along = dot(place, wind), across = dot(place, float2(-wind.y, wind.x));
    float time = _Time.y * _TrailheadWind.w;
    float wave = sin(along * 0.16 - time * 1.1 + 1.4 * sin(across * 0.09 + time * 0.23));
    float swell = sin(along * 0.047 - time * 0.41 + 2.1);
    return saturate(0.5 + 0.32 * wave + 0.25 * swell);
}

// How far something at 'place' moves that can bend by 'bend' meters. 'phase' keeps neighbors apart.
float3 WindOffset(float2 place, float phase, float bend, float quickness)
{
    float2 wind = _TrailheadWind.xy;
    float time = _Time.y * _TrailheadWind.w * quickness;
    float gust = WindGust(place);
    float lean = 0.55 * gust + (0.2 + 0.35 * gust) * sin(time * 1.9 + phase);
    float side = (0.15 + 0.2 * gust) * sin(time * 1.37 + phase * 1.7 + 0.8);
    float2 move = (wind * lean + float2(-wind.y, wind.x) * side) * (bend * _TrailheadWind.z);
    return float3(move.x, 0, move.y);
}

#endif
