#ifndef WOTER_REFLECTIONS_INCLUDED
#define WOTER_REFLECTIONS_INCLUDED

#include "UnityCG.cginc"

// =============================================================================
// WoterShoder Performance-First Reflection Pipeline (PC VR & Meta Quest)
// Compile-time modes (#pragma shader_feature_local):
//   1. _REFLECTIONMODE_PROBES (Default, fastest):
//      Box-projected unity_SpecCube0 + UNITY_BRANCH unity_SpecCube1 probe blending, 0 planar taps.
//   2. _REFLECTIONMODE_AVATARMIRRORANDPROBES (VRChat Hybrid):
//      World/sky from Reflection Probe + stereo VRChat planar mirror (_ReflectionTex0/_ReflectionTex1)
//      cleared to RGBA(0,0,0,0) for Avatar layers, composited with premultiplied Porter-Duff OVER
//      so semi-transparent avatar hair/visors/glasses & additive FX have zero dark halos.
//   3. _REFLECTIONMODE_FULLMIRROR (Planar Mirror Alone):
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

// Fast slab-intersection Box Projection for finite indoor/shoreline Reflection Probes.
inline float3 WoterBoxProjectDirection(
    float3 worldReflDir,
    float3 worldPos,
    float4 probePos,
    float4 boxMin,
    float4 boxMax)
{
    #if defined(UNITY_SPECCUBE_BOX_PROJECTION)
        UNITY_BRANCH
        if (probePos.w > 0.0f)
        {
            float3 safeDir = worldReflDir + float3(
                abs(worldReflDir.x) < 1e-5f ? 1e-5f : 0.0f,
                abs(worldReflDir.y) < 1e-5f ? 1e-5f : 0.0f,
                abs(worldReflDir.z) < 1e-5f ? 1e-5f : 0.0f);
            float3 nrdir = normalize(safeDir);
            float3 rbmax = (boxMax.xyz - worldPos) / nrdir;
            float3 rbmin = (boxMin.xyz - worldPos) / nrdir;
            float3 rbminmax = (nrdir > 0.0f) ? rbmax : rbmin;
            float dist = min(min(rbminmax.x, rbminmax.y), rbminmax.z);
            return (worldPos + nrdir * dist) - probePos.xyz;
        }
    #endif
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
        float3 dir0 = enableBoxProj > 0.5h
            ? WoterBoxProjectDirection((float3)guardedDir, worldPos, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax)
            : (float3)guardedDir;

        half4 raw0 = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, dir0, mip);
        half3 probe0 = DecodeHDR(raw0, unity_SpecCube0_HDR);

        #if defined(UNITY_SPECCUBE_BLENDING)
            float blendWeight = unity_SpecCube0_BoxMin.w;
            UNITY_BRANCH
            if (blendWeight < 0.999f)
            {
                float3 dir1 = enableBoxProj > 0.5h
                    ? WoterBoxProjectDirection((float3)guardedDir, worldPos, unity_SpecCube1_ProbePosition, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax)
                    : (float3)guardedDir;
                half4 raw1 = UNITY_SAMPLE_TEXCUBE_SAMPLER_LOD(unity_SpecCube1, unity_SpecCube0, dir1, mip);
                half3 probe1 = DecodeHDR(raw1, unity_SpecCube1_HDR);
                probe0 = lerp(probe1, probe0, (half)blendWeight);
            }
        #endif

        bool isLocalProbe = unity_SpecCube0_ProbePosition.w > 0.0f;
        half probeSunScale = isLocalProbe ? 1.0h : sunElevationFactor;
        half probeLum = dot(probe0, half3(0.2126h, 0.7152h, 0.0722h));
        return probeLum > 1e-4h
            ? (probe0 * probeSunScale)
            : (analyticSky * max(half3(0.08h, 0.08h, 0.10h), ShadeSH9(half4(0.0h, 1.0h, 0.0h, 1.0h))));
    #else
        return analyticSky;
    #endif
}

inline half4 SampleWoterStereoPlanarMirror(float4 mirrorScreenPos, half2 worldSlopeXz, half distortion)
{
    float invW = rcp(max(mirrorScreenPos.w, 1e-4f));
    // Transform world wave slope into camera view space so ripples distort screen-aligned regardless of yaw/pitch.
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

    #elif defined(_REFLECTIONMODE_AVATARMIRRORANDPROBES)
        half3 probeEnv = SampleWoterProbeCubemaps(
            worldPos, reflDir, roughness, enableBoxProj, sunElevationFactor, horizonFallback, zenithFallback);
        if (!hasBoundMirrorRt)
        {
            return probeEnv * reflectionIntensity;
        }

        // Premultiplied Porter-Duff OVER avoids dark borders on semi-transparent avatar hair/glasses/FX.
        half4 avatarMirror = SampleWoterStereoPlanarMirror(mirrorProj, worldSlopeXz, mirrorDistortion);
        half avatarCov = saturate(avatarMirror.a);
        return (probeEnv * (1.0h - avatarCov) + avatarMirror.rgb) * reflectionIntensity;

    #else
        return SampleWoterProbeCubemaps(
            worldPos, reflDir, roughness, enableBoxProj, sunElevationFactor, horizonFallback, zenithFallback)
            * reflectionIntensity;
    #endif
}

#endif
