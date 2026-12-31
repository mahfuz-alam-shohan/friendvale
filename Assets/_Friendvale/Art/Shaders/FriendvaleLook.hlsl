#ifndef FRIENDVALE_LOOK
#define FRIENDVALE_LOOK

// Light, fog and colour shared by every Friendvale shader. The numbers come from SkyMood (one set per
// time of day). Colour grading happens here, on the drawn surface itself, so the phone never needs a
// full-screen pass for it.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half4 _FvSky;        // light from above (linear)
half4 _FvHorizon;    // light from the sides
half4 _FvGround;     // light bounced from below
half4 _FvUp;         // how much more comes from above than from the sides, and from below (SkyMood takes the differences once, not every dot)
half4 _FvDown;
half4 _FvFogColor;   // rgb: far haze (as shown, linear)
float4 _FvFog;       // x: start, y: 1 / (end - start), z: most haze (0..1)
half4 _FvGrade;      // rgb: warmth of the picture, a: exposure
half4 _FvNight;      // x: 0 by day, 1 at night; y: saturation
half4 _FvGreen;      // rgb: the light that whatever grows and the ground under it take; 1 by day, calmer at night so that the lamps stand out

// The wind's time: the game's clock, or in a film taken picture by picture the film's own (x when y is 1).
float4 _FvWindClock;
float FvWindTime() { return lerp(_Time.y, _FvWindClock.x, _FvWindClock.y); }

// The light from all round on something that looks this much up (1) or down (-1): from the sides towards the sky or towards the ground.
// Without a choice between two sums, or the phone's chip works in long numbers here.
half3 FvAmbientUp(half up)
{
    return _FvHorizon.rgb + _FvUp.rgb * max(up, 0.0h) + _FvDown.rgb * max(-up, 0.0h);
}
// Lamplight of the one lit yard or room near the player (petrol station, garage, shop) on whoever moves about in it: worked out at the corners. Places.cs
// sets it: middle and 1 / reach; its light, none by day.
float4 _FvLampAt;
half4 _FvLampLight;
// The four street lamps nearest the player, side by side (StreetLamps.cs): where east, where north, and how strong; nothing when unset.
float4 _FvLampsX, _FvLampsZ;
half4 _FvLampsOn;
half FvLampNear(float3 positionWS, half up)
{
    float3 d = (positionWS - _FvLampAt.xyz) * _FvLampAt.w;
    float4 x = _FvLampsX - positionWS.x, z = _FvLampsZ - positionWS.z;
    half street = dot(saturate(_FvLampsOn - (x * x + z * z) * 0.0178), half4(1.0h, 1.0h, 1.0h, 1.0h));    // 7.5 m from the post there is none left
    return saturate(max(saturate(1.0 - dot(d, d)), street)) * (0.7h + 0.3h * up);
}

half3 FvAmbient(half3 n) { return FvAmbientUp(n.y); }

// Filmic curve: deep but open shadows, bright parts roll off softly instead of burning out.
half3 FvTone(half3 c)
{
    c *= _FvGrade.a;
    c = saturate((c * (2.51h * c + 0.03h)) / (c * (2.43h * c + 0.59h) + 0.14h));
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    // The bracketed parts are the same for the whole picture; the chip works them out once.
    return c * (_FvGrade.rgb * _FvNight.y) + l * (_FvGrade.rgb * (1.0h - _FvNight.y));
}

// No two trees have quite the same green: warmer, cooler, lighter or deeper from its place, slowly changing so that
// the model and the flat picture of one tree agree.
half3 FvOwnGreen(float2 foot)
{
    half a = sin(foot.x * 1.73 + foot.y * 2.31), b = sin(foot.x * 0.91 - foot.y * 1.37);
    return half3(1.0h + 0.10h * a, 1.0h + 0.01h * a, 1.0h - 0.07h * a) * (1.0h + 0.11h * b);
}

half FvFogAmount(float3 positionWS)
{
    float d = distance(positionWS, _WorldSpaceCameraPos);
    half f = saturate((d - _FvFog.x) * _FvFog.y);
    return f * f * _FvFog.z;   // clear air for a long way, then quickly thicker
}

half3 FvFinish(half3 lit, half fog)
{
    return lerp(FvTone(lit), _FvFogColor.rgb, fog);
}

float4 FvShadowCoord(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    return TransformWorldToShadowCoord(positionWS);
#else
    return float4(0, 0, 0, 0);
#endif
}

// The sun's shadow at a spot. High has soft edges: four smoothed reads that lie 0.9 texels to each corner blur as wide as
// Unity's nine (a spread of 1.0 texel for both), for less than half the work.
half FvSunSeen(float4 coord)
{
#if defined(_SHADOWS_SOFT) && !defined(_MAIN_LIGHT_SHADOWS_SCREEN) && (defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE))
    float4 o = GetMainLightShadowSamplingData().shadowmapSize.xyxy * float4(0.9, 0.9, -0.9, 0.9);
    half s = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(coord.xy + o.xy, coord.z))
           + SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(coord.xy - o.xy, coord.z))
           + SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(coord.xy + o.zw, coord.z))
           + SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(coord.xy - o.zw, coord.z));
    return coord.z <= 0.0 || coord.z >= 1.0 ? 1.0h : lerp(1.0h, s * 0.25h, GetMainLightShadowParams().x);
#else
    return MainLightRealtimeShadow(coord);
#endif
}

// The same for a surface that already knows how far the viewer is (squared), or how much the shadows have faded there (1: gone).
half FvShadowFaded(float3 coord, half fade)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    // Past the shadows' reach nothing is read from the shadow map at all: most of a wide view.
    UNITY_BRANCH if (fade > 0.996h) return 1.0h;
    return lerp(FvSunSeen(float4(coord, 0)), 1.0h, fade);
#else
    return 1.0h;
#endif
}

half FvShadowAt(float3 coord, float far2) { return FvShadowFaded(coord, saturate(far2 * _MainLightShadowParams.z + _MainLightShadowParams.w)); }

half FvShadowFade(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    return GetMainLightShadowFade(positionWS);
#else
    return 1.0h;
#endif
}

half FvShadow(float4 coord, float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    // Past the shadows' reach nothing is read from the shadow map at all: most of a wide view.
    half fade = GetMainLightShadowFade(positionWS);
    UNITY_BRANCH if (fade > 0.996h) return 1.0h;
    return lerp(FvSunSeen(coord), 1.0h, fade);
#else
    return 1.0h;
#endif
}

#endif
