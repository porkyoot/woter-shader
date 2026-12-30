#ifndef WOTER_REFLECTIONS_INCLUDED
#define WOTER_REFLECTIONS_INCLUDED

#include "UnityCG.cginc"

// =============================================================================
// WoterShoder Performance-First Reflection Pipeline (PC VR & Meta Quest)
// Compile-time modes (#pragma shader_feature_local):
//   1. _REFLECTIONMODE_PROBES (Default, fastest):
//      Forward-only Box-Projected unity_SpecCube0 with per-pixel containment fade
//      (works across all Unity Graphics Tiers without relying on UNITY_SPECCUBE_BOX_PROJECTION),
//      plus strict blendWeight-guarded unity_SpecCube1 fallback so a single local probe
//      never leaks infinite radiating beams onto distant open water.
//   2. _REFLECTIONMODE_FULLMIRROR (VRChat Planar Mirror Alone):
//      0 cubemap taps; stereo VRChat planar mirror alone (with Scene View unbound-RT fallback).
// =============================================================================

sampler2D _ReflectionTex0;
sampler2D _ReflectionTex1;
float4 _ReflectionTex0_TexelSize;

inline half3 EvaluateWoterAnalyticSky(half3 reflDir, half3 horizonRgb, half3 zenithRgb)
{
    half skyElev = sqrt(saturate(reflDir.y + 0.08h));
    return lerp(horizonRgb, zenithRgb, skyElev);
}

// Per-pixel containment weight in [0, 1] for a finite Box-Projected Reflection Probe volume.
// Unconditional on UNITY_SPECCUBE_BOX_PROJECTION so local probes are strictly bounded on all PC/Quest tiers.
inline half EvaluateWoterProbeContainment(
    float3 worldPos,
    float4 probePos,
    float4 boxMin,
    float4 boxMax)
{
    if (probePos.w > 0.0f)
    {
        float3 boxCenter = 0.5f * (boxMin.xyz + boxMax.xyz);
        float3 boxHalf = max(0.5f * (boxMax.xyz - boxMin.xyz), float3(0.05f, 0.05f, 0.05f));
        float3 rel = abs(worldPos - boxCenter) / boxHalf;
        float edgeRatio = max(rel.x, max(rel.y, rel.z));
        return 1.0h - smoothstep(0.86h, 1.00h, (half)edgeRatio);
    }

    return 1.0h;
}

// Forward-only slab-intersection Box Projection for finite indoor/shoreline Reflection Probes.
inline float3 WoterBoxProjectDirection(
    float3 worldReflDir,
    float3 worldPos,
    float4 probePos,
    float4 boxMin,
    float4 boxMax)
{
    UNITY_BRANCH
    if (probePos.w > 0.0f)
    {
        float3 clampedPos = clamp(worldPos, boxMin.xyz, boxMax.xyz);
        float3 safeDir = worldReflDir + float3(
            abs(worldReflDir.x) < 1e-5f ? 1e-5f : 0.0f,
            abs(worldReflDir.y) < 1e-5f ? 1e-5f : 0.0f,
            abs(worldReflDir.z) < 1e-5f ? 1e-5f : 0.0f);
        float3 nrdir = normalize(safeDir);
        float3 rbmax = (boxMax.xyz - clampedPos) / nrdir;
        float3 rbmin = (boxMin.xyz - clampedPos) / nrdir;
        float3 rbminmax = (nrdir > 0.0f) ? rbmax : rbmin;
        float dist = max(min(min(rbminmax.x, rbminmax.y), rbminmax.z), 0.0f);
        return (clampedPos + nrdir * dist) - probePos.xyz;
    }

    return worldReflDir;
}

inline half3 SampleWoterProbeCubemaps(
    float3 worldPos,
    half3 reflDir,
    half roughness,
    half enableBoxProj,
    half sunElevationFactor,
    half3 horizonFallback,
    half3 zenithFallback)
{
    // Prevent steep back-tilted wave facets from dipping into dark underground cubemap hemispheres.
    half3 guardedDir = normalize(half3(reflDir.x, max(reflDir.y, -0.03h), reflDir.z));
    half3 analyticSky = EvaluateWoterAnalyticSky(guardedDir, horizonFallback, zenithFallback) * sunElevationFactor;

    #if defined(UNITY_PASS_FORWARDBASE)
        float mip = saturate((float)roughness) * 6.0f;
        bool useBox = enableBoxProj > 0.5h;
        bool isLocalBox0 = useBox && (unity_SpecCube0_ProbePosition.w > 0.0f);

        half contain0 = isLocalBox0
            ? EvaluateWoterProbeContainment(worldPos, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax)
            : 1.0h;

        half3 probe0 = analyticSky;
        bool hasValidProbe0 = false;
        UNITY_BRANCH
        if (contain0 > 1e-3h)
        {
            float3 dir0 = isLocalBox0
                ? WoterBoxProjectDirection((float3)guardedDir, worldPos, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax)
                : (float3)guardedDir;
            half4 raw0 = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, dir0, mip);
            half3 decoded0 = DecodeHDR(raw0, unity_SpecCube0_HDR);
            bool isLocal0 = unity_SpecCube0_ProbePosition.w > 0.0f;
            if (dot(decoded0, half3(0.2126h, 0.7152h, 0.0722h)) > 1e-4h)
            {
                probe0 = decoded0 * (isLocal0 ? 1.0h : sunElevationFactor);
                hasValidProbe0 = true;
            }
        }

        // CRITICAL: Only sample unity_SpecCube1 when Unity actually bound a second probe (blendWeight < 0.999).
        // Under ReflectionProbeUsage.BlendProbes with 1 probe, blendWeight == 1.0 and SpecCube1 is unbound/stale.
        half3 outsideFallback = analyticSky;
        half blendWeight = saturate((half)unity_SpecCube0_BoxMin.w);
        #if defined(UNITY_SPECCUBE_BLENDING)
            UNITY_BRANCH
            if (blendWeight < 0.999h)
            {
                bool isLocalBox1 = useBox && (unity_SpecCube1_ProbePosition.w > 0.0f);
                half contain1 = isLocalBox1
                    ? EvaluateWoterProbeContainment(worldPos, unity_SpecCube1_ProbePosition, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax)
                    : 1.0h;
                if (contain1 > 1e-3h)
                {
                    float3 dir1 = isLocalBox1
                        ? WoterBoxProjectDirection((float3)guardedDir, worldPos, unity_SpecCube1_ProbePosition, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax)
                        : (float3)guardedDir;
                    half4 raw1 = UNITY_SAMPLE_TEXCUBE_SAMPLER_LOD(unity_SpecCube1, unity_SpecCube0, dir1, mip);
                    half3 decoded1 = DecodeHDR(raw1, unity_SpecCube1_HDR);
                    bool isLocal1 = unity_SpecCube1_ProbePosition.w > 0.0f;
                    if (dot(decoded1, half3(0.2126h, 0.7152h, 0.0722h)) > 1e-4h)
                    {
                        half3 probe1 = decoded1 * (isLocal1 ? 1.0h : sunElevationFactor);
                        outsideFallback = lerp(outsideFallback, probe1, contain1);
                    }
                }
            }
        #endif

        half effectiveWeight0 = hasValidProbe0 ? (isLocalBox0 ? contain0 : blendWeight) : 0.0h;
        return lerp(outsideFallback, probe0, effectiveWeight0);
    #else
        return analyticSky;
    #endif
}

inline half4 SampleWoterStereoPlanarMirror(float4 mirrorScreenPos, half2 worldSlopeXz, half distortion)
{
    float invW = rcp(max(mirrorScreenPos.w, 1e-4f));
    float2 viewSlope = mul((float3x3)UNITY_MATRIX_V, float3((float)worldSlopeXz.x, 0.0f, (float)worldSlopeXz.y)).xy;
    float distScale = saturate(2.2f * invW + 0.18f);
    float2 uv = mirrorScreenPos.xy * invW + viewSlope * ((float)distortion * distScale);
    uv = clamp(uv, float2(0.002f, 0.002f), float2(0.998f, 0.998f));

    #if defined(UNITY_SINGLE_PASS_STEREO) || defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
        return unity_StereoEyeIndex == 0 ? tex2D(_ReflectionTex0, uv) : tex2D(_ReflectionTex1, uv);
    #else
        return tex2D(_ReflectionTex0, uv);
    #endif
}

inline half3 EvaluateWoterReflection(
    float3 worldPos,
    half3 reflDir,
    float4 mirrorProj,
    half2 worldSlopeXz,
    half roughness,
    half enableBoxProj,
    half mirrorDistortion,
    half reflectionIntensity,
    half sunElevationFactor,
    half3 horizonFallback,
    half3 zenithFallback)
{
    bool hasBoundMirrorRt = _ReflectionTex0_TexelSize.z > 16.0f;

    #if defined(_REFLECTIONMODE_FULLMIRROR)
        if (!hasBoundMirrorRt)
        {
            return EvaluateWoterAnalyticSky(reflDir, horizonFallback, zenithFallback)
                 * (sunElevationFactor * reflectionIntensity);
        }

        half4 fullMirror = SampleWoterStereoPlanarMirror(mirrorProj, worldSlopeXz, mirrorDistortion);
        half3 skyRemainder = EvaluateWoterAnalyticSky(reflDir, horizonFallback, zenithFallback)
                           * (sunElevationFactor * (1.0h - saturate(fullMirror.a)));
        return (fullMirror.rgb + skyRemainder) * reflectionIntensity;

    #else
        return SampleWoterProbeCubemaps(
            worldPos, reflDir, roughness, enableBoxProj, sunElevationFactor, horizonFallback, zenithFallback)
            * reflectionIntensity;
    #endif
}

#endif
