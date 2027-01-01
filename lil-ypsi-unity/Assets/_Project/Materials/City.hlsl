#ifndef LILYPSI_CITY
#define LILYPSI_CITY
// Shared by all passes of "LilYpsi/City", and the lamps also by "LilYpsi/Fit".
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

#ifndef LILYPSI_OWN_MATERIAL // the shader of people brings its own
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_ReliefMap); SAMPLER(sampler_ReliefMap);

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor, _EmissionColor;
float4 _LampUv;
half _Smoothness, _Metallic, _Bump, _Patchy, _WorldMetres, _NightGlow, _PictureGlow, _Coat, _Mixed, _Solid;
CBUFFER_END
#endif

// Set by NightLights and DayNight for the whole city.
#define MOST_LIGHTS 24
float4 _CityLightAt[MOST_LIGHTS];     // where, and 1 / reach
float4 _CityLightColour[MOST_LIGHTS]; // colour, and how narrow the beam is (0 = shines all around)
float4 _CityLightWay[MOST_LIGHTS];    // which way, and the cosine of the edge of the beam
float _CityLightCount;
float _CityNight;                     // 0 by day, 1 at night

float CityHash(float2 p)
{
    p = frac(p * float2(0.1031, 0.1030));
    p += dot(p, p.yx + 33.33);
    return frac((p.x + p.y) * p.x);
}

float CityNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(CityHash(i), CityHash(i + float2(1, 0)), f.x), lerp(CityHash(i + float2(0, 1)), CityHash(i + 1), f.x), f.y);
}

// One layer of leaves: how much leaf there is here (x) and how light that leaf is (y).
half2 CityLeaf(float2 p)
{
    float2 cell = floor(p);
    float luck = CityHash(cell), turn = luck * 6.28;
    float2 f = frac(p) - 0.5 + (float2(luck, frac(luck * 7.3)) - 0.5) * 0.4;
    f = float2(f.x * cos(turn) - f.y * sin(turn), f.x * sin(turn) + f.y * cos(turn));
    return half2(smoothstep(0.50, 0.40, length(f * float2(0.95, 1.7))), frac(luck * 13.7));
}

// Lamps, headlights and police lights. A plain sum, so there is no limit per object and nothing pops.
half3 CityLights(float3 at, half3 normal, half3 view, half3 colour, half gloss)
{
    half3 sum = 0;
    int count = (int)_CityLightCount;
    for (int i = 0; i < count; i++)
    {
        float3 to = _CityLightAt[i].xyz - at;
        float far = dot(to, to) * _CityLightAt[i].w * _CityLightAt[i].w;
        if (far >= 1) continue;
        half3 way = (half3)(to * rsqrt(max(dot(to, to), 0.01)));
        half fade = (half)((1 - far) * (1 - far) / (1 + 24 * far));
        half edge = (half)_CityLightWay[i].w;
        half beam = _CityLightColour[i].w > 0 ? smoothstep(edge, lerp(edge, 1, 0.9), dot(-way, (half3)_CityLightWay[i].xyz)) : 1;
        // A little wrapped, so a road lit from a low headlight is not black.
        half facing = saturate(dot(normal, way) * 0.85 + 0.15);
        half3 light = (half3)_CityLightColour[i].rgb * (fade * beam);
        #if defined(LILYPSI_RICH)
        half shine = pow(saturate(dot(normal, normalize(way + view))), 8 + gloss * 120) * gloss;
        sum += light * (colour * facing + shine * facing);
        #else
        sum += light * colour * facing;
        #endif
    }
    return sum;
}
#endif
