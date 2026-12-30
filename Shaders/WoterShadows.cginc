#ifndef WOTER_SHADOWS_INCLUDED
#define WOTER_SHADOWS_INCLUDED

#include "UnityCG.cginc"

// =============================================================================
// WoterShoder Unified Realtime & Baked Water Shadow Pipeline
// Supports 4 compile-time modes (#pragma shader_feature_local):
//   - _SHADOWMODE_OFF              : 0 taps, 0 ALU (ultra-low-end fallback)
//   - _SHADOWMODE_REALTIME         : 4-tap PCF world-space sun depth map + native UNITY_LIGHT_ATTENUATION
//   - _SHADOWMODE_BAKED            : 1-tap offline 16-ray soft penumbra + sky AO + baked local lights + baked sun dir
//   - _SHADOWMODE_REALTIMEANDBAKED : High-fidelity static baked penumbra combined with live dynamic avatar/prop shadows
//
// _BakedShadowMap RGBA32 Layout (1 tap at runtime, 0.00 ms shadow-caster cost):
//   R : Soft solar-disk penumbra visibility [0 = full shadow, 1 = full sun] at y = _WaterSurfaceY
//   G : Hemisphere sky / roof ambient visibility [0 = enclosed cave, 1 = open sky] (dims sky reflections indoors!)
//   B : Normalized baked local Point/Spot light luminance at y = _WaterSurfaceY
//   A : Packed bake-time sun azimuth angle (u = angle / 2pi; 0 = unset) for pure-Baked scenes without realtime sun
// =============================================================================

sampler2D _BakedShadowMap;
float4 _BakedShadowBounds; // (minX, minZ, invSizeX, invSizeZ)
half _ShadowStrength;
half _ShadowSpecSuppression;

sampler2D _WoterRealtimeShadowTex;
float4 _WoterRealtimeShadowTex_TexelSize;
float4x4 _WoterWorldToSunShadow;
half _WoterRealtimeShadowActive;

struct WoterShadowSample
{
    half sunVis;          // [0..1] direct solar visibility (attenuates glints, caustics, ceiling patterns, direct diffuse)
    half skyVis;          // [0..1] overhead sky visibility (dims specular sky reflections under roofs/shadows)
    half bakedLocalLight; // [0..2] extra baked Point/Spot light energy on water plane
    float3 bakedSunDir;   // reconstructed sun direction when scene directional light is pure Baked
    bool hasBakedSunDir;
};

// Smooth bilinear-interpolated 4-tap PCF lookup into the dirty-tracked 256x256 orthographic sun depth map.
inline half SampleWoterRealtimeWorldShadow(float3 worldPos)
{
    if (_WoterRealtimeShadowActive < 0.5h) return 1.0h;

    float3 sc = mul(_WoterWorldToSunShadow, float4(worldPos, 1.0f)).xyz;
    float2 edge = min(sc.xy, 1.0f - sc.xy);
    float borderFade = smoothstep(0.0f, 0.06f, min(edge.x, edge.y));
    if (borderFade <= 1e-4f || sc.z <= 0.0f || sc.z >= 0.995f) return 1.0h;

    float testZ = sc.z - 0.0055f;
    float2 texSize = max(_WoterRealtimeShadowTex_TexelSize.zw, float2(64.0f, 64.0f));
    float2 texelPos = sc.xy * texSize - 0.5f;
    float2 f = frac(texelPos);
    float2 baseUv = (floor(texelPos) + 0.5f) * _WoterRealtimeShadowTex_TexelSize.xy;
    float2 stepUv = _WoterRealtimeShadowTex_TexelSize.xy;

    half s00 = tex2Dlod(_WoterRealtimeShadowTex, float4(baseUv, 0.0f, 0.0f)).r >= testZ ? 1.0h : 0.0h;
    half s10 = tex2Dlod(_WoterRealtimeShadowTex, float4(baseUv + float2(stepUv.x, 0.0f), 0.0f, 0.0f)).r >= testZ ? 1.0h : 0.0h;
    half s01 = tex2Dlod(_WoterRealtimeShadowTex, float4(baseUv + float2(0.0f, stepUv.y), 0.0f, 0.0f)).r >= testZ ? 1.0h : 0.0h;
    half s11 = tex2Dlod(_WoterRealtimeShadowTex, float4(baseUv + stepUv, 0.0f, 0.0f)).r >= testZ ? 1.0h : 0.0h;

    half rawVis = lerp(lerp(s00, s10, (half)f.x), lerp(s01, s11, (half)f.x), (half)f.y);
    return lerp(1.0h, rawVis, (half)borderFade);
}

// 1-tap lookup into the pre-baked 16-ray soft penumbra & baked-light water map.
inline void SampleWoterBakedWaterMap(
    float2 worldXz,
    out half bakedSunVis,
    out half bakedSkyVis,
    out half bakedLocalLum,
    out float3 bakedSunDir,
    out bool hasBakedDir)
{
    bakedSunVis = 1.0h;
    bakedSkyVis = 1.0h;
    bakedLocalLum = 0.0h;
    bakedSunDir = float3(0.25f, 0.85f, 0.45f);
    hasBakedDir = false;

    if (_BakedShadowBounds.z <= 1e-6f || _BakedShadowBounds.w <= 1e-6f) return;
    float2 uv = (worldXz - _BakedShadowBounds.xy) * _BakedShadowBounds.zw;
    if (uv.x < 0.0f || uv.x > 1.0f || uv.y < 0.0f || uv.y > 1.0f) return;

    float2 edge = min(uv, 1.0f - uv);
    half fade = (half)smoothstep(0.0f, 0.03f, min(edge.x, edge.y));
    half4 tap = tex2D(_BakedShadowMap, uv);

    bakedSunVis = lerp(1.0h, tap.r, fade);
    bakedSkyVis = lerp(1.0h, tap.g, fade);
    bakedLocalLum = tap.b * 2.0h * fade;

    if (tap.a > 0.02h)
    {
        float azim = ((float)tap.a - 0.04f) * (6.2831853f / 0.96f);
        bakedSunDir = normalize(float3(cos(azim) * 0.62f, 0.78f, sin(azim) * 0.62f));
        hasBakedDir = true;
    }
}

// Unified entry point called by Surface, Underwater Caustic Floor, and Indoor Pool Projector.
inline WoterShadowSample EvaluateWoterShadows(
    float3 shadowWorldPos,
    half nativeUnityAtten,
    half shadowStrength)
{
    WoterShadowSample o;
    o.sunVis = 1.0h;
    o.skyVis = 1.0h;
    o.bakedLocalLight = 0.0h;
    o.bakedSunDir = float3(0.25f, 0.85f, 0.45f);
    o.hasBakedSunDir = false;

    #if defined(_SHADOWMODE_OFF)
        return o;
    #elif defined(_SHADOWMODE_BAKED)
        half bSun, bSky, bLoc;
        SampleWoterBakedWaterMap(shadowWorldPos.xz, bSun, bSky, bLoc, o.bakedSunDir, o.hasBakedSunDir);
        half combined = min(bSun, nativeUnityAtten);
        o.sunVis = lerp(1.0h, combined, shadowStrength);
        o.skyVis = lerp(1.0h, bSky, shadowStrength);
        o.bakedLocalLight = bLoc;
        return o;
    #elif defined(_SHADOWMODE_REALTIMEANDBAKED)
        half bSun, bSky, bLoc;
        SampleWoterBakedWaterMap(shadowWorldPos.xz, bSun, bSky, bLoc, o.bakedSunDir, o.hasBakedSunDir);
        half rtSun = min(SampleWoterRealtimeWorldShadow(shadowWorldPos), nativeUnityAtten);
        o.sunVis = lerp(1.0h, min(bSun, rtSun), shadowStrength);
        o.skyVis = lerp(1.0h, bSky, shadowStrength);
        o.bakedLocalLight = bLoc;
        return o;
    #else // _SHADOWMODE_REALTIME (Default)
        half rtSun = min(SampleWoterRealtimeWorldShadow(shadowWorldPos), nativeUnityAtten);
        o.sunVis = lerp(1.0h, rtSun, shadowStrength);
        return o;
    #endif
}

// Computes specular reflection dimming factor so shadows visibly suppress bright sky glare on water.
inline half ComputeWoterShadowReflectionFactor(WoterShadowSample s, half specSuppression)
{
    half occ = min(s.sunVis, s.skyVis);
    return lerp(1.0h, occ, saturate(specSuppression));
}

// Resolves shadowed direct/baked surface lighting inputs for DirectionalTint (keeps WoterSurfacePasses concise).
inline half ResolveWoterSurfaceShadowLighting(
    float3 worldPos,
    half unityAtten,
    bool hasRealtimeSun,
    float3 primaryLightDir,
    half3 rawSunColor,
    inout half3 bakedGi,
    half3 bakedDomDir,
    out float3 activeDir,
    out half3 activeLightCol)
{
    WoterShadowSample sh = EvaluateWoterShadows(worldPos, unityAtten, _ShadowStrength);
    bakedGi += sh.bakedLocalLight * half3(0.95h, 0.90h, 0.82h);

    if (hasRealtimeSun)
    {
        activeDir = primaryLightDir;
        activeLightCol = rawSunColor * (unityAtten * sh.sunVis);
    }
    else
    {
        activeDir = sh.hasBakedSunDir ? sh.bakedSunDir : (float3)bakedDomDir;
        activeLightCol = (bakedGi * 0.65h) * sh.sunVis;
    }

    return ComputeWoterShadowReflectionFactor(sh, _ShadowSpecSuppression);
}

#endif
