#ifndef WOTER_REFLECTIONS_INCLUDED
#define WOTER_REFLECTIONS_INCLUDED

#include "UnityCG.cginc"

// =============================================================================
// WoterShoder Performance-First Reflection Pipeline (PC VR & Meta Quest)
//   1. _REFLECTIONMODE_PROBES (Default, fastest):
//      Forward-only Box-Projected unity_SpecCube0 with wide 32% smooth containment fade,
//      horizon/floor hemisphere guards preventing dark underground probe seams, and
//      strict blendWeight-guarded unity_SpecCube1 blending.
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

// Per-pixel containment weight in [0, 1] with wide soft feathering (0.68..1.00) to avoid box seams.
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
        return 1.0h - smoothstep(0.68h, 1.00h, (half)edgeRatio);
    }

    return 1.0h;
}

// Forward-only slab-intersection Box Projection with horizon-floor guard (never dips into dark probe floor).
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
        float3 hitVec = (clampedPos + nrdir * dist) - probePos.xyz;
        // Clamp minimum elevation relative to probe center so water below probePos.y never samples dark floor/ground.
        float horizLen = max(length(hitVec.xz), 0.01f);
        hitVec.y = max(hitVec.y, horizLen * 0.04f);
        return hitVec;
    }

    return worldReflDir;
}

inline half3 SanitizeProbeSample(
    half3 decoded,
    half3 analyticSky,
    bool isLocal,
    half sunElevationFactor,
    out half validity)
{
    half lum = dot(decoded, half3(0.2126h, 0.7152h, 0.0722h));
    validity = smoothstep(0.004h, 0.045h, lum);
    half3 scaled = decoded * (isLocal ? 1.0h : sunElevationFactor);
    // Soft ambient floor prevents dark cubemap edges/borders from punching black outlines into bright water.
    return max(scaled, analyticSky * (isLocal ? 0.28h : 0.35h));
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
    // Lift grazing ripple reflection vectors strictly above horizon (+0.045) so cubemaps never sample dark ground.
    half3 guardedDir = normalize(half3(reflDir.x, max(reflDir.y, 0.045h), reflDir.z));
    half3 analyticSky = EvaluateWoterAnalyticSky(guardedDir, horizonFallback, zenithFallback) * sunElevationFactor;

    #if defined(UNITY_PASS_FORWARDBASE)
        float mip = saturate((float)roughness) * 6.0f;
        bool useBox = enableBoxProj > 0.5h;
        bool isLocalBox0 = useBox && (unity_SpecCube0_ProbePosition.w > 0.0f);

        half contain0 = isLocalBox0
            ? EvaluateWoterProbeContainment(worldPos, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax)
            : 1.0h;

        half3 probe0 = analyticSky;
        half valid0 = 0.0h;
        UNITY_BRANCH
        if (contain0 > 1e-3h)
        {
            float3 dir0 = isLocalBox0
                ? WoterBoxProjectDirection((float3)guardedDir, worldPos, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax)
                : (float3)guardedDir;
            half4 raw0 = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, dir0, mip);
            half3 decoded0 = DecodeHDR(raw0, unity_SpecCube0_HDR);
            bool isLocal0 = unity_SpecCube0_ProbePosition.w > 0.0f;
            probe0 = SanitizeProbeSample(decoded0, analyticSky, isLocal0, sunElevationFactor, valid0);
        }

        // Only sample unity_SpecCube1 when Unity actually bound a second probe (blendWeight < 0.999).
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
                    half valid1;
                    half3 probe1 = SanitizeProbeSample(decoded1, analyticSky, isLocal1, sunElevationFactor, valid1);
                    outsideFallback = lerp(outsideFallback, probe1, contain1 * valid1);
                }
            }
        #endif

        half effectiveWeight0 = valid0 * (isLocalBox0 ? contain0 : blendWeight);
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
