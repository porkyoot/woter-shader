#ifndef WOTER_WAVE_ANIMATION_INCLUDED
#define WOTER_WAVE_ANIMATION_INCLUDED

#include "WoterDistortionLut.cginc"

// =============================================================================
// WoterShoder Dispersive Multi-Octave Wave & Caustic Animation
// Animates the baked 512x512 2D-IFFT + 1M-ray Snell Caustic LUT with:
//   1. [3/2] Pade rational tanh(k*H) finite-depth dispersion (exact tanh(x)~x for small kH, 0 exp)
//   2. Capillary-gravity phase velocity c_p(k) = sqrt((g/k + (sigma/rho)*k) * tanh(k*H))
//   3. Vertex-stage UV rotation & pop-free frac(rate * t) axial phase wrapping
//   4. Fragment-stage small-angle Stokes orbital domain warp (couples harmonics to primary swells)
//   5. Exact 2x2 orthogonal chain-rule un-rotation of Mikkelsen surface slopes into world XZ
// =============================================================================

#define WOTER_ANIM_PI 3.14159265359f
#define WOTER_ANIM_TWO_PI 6.28318530718f
#define WOTER_ANIM_GRAVITY 9.80665f
#define WOTER_ANIM_SIGMA_RHO 7.28e-5f

struct WoterAnimatedUvs
{
    float4 uv12; // xy = Octave 1 swell UV, zw = Octave 2 chop harmonic UV
    float2 uv3;  // xy = Octave 3 capillary ripple UV
};

// Lambert [5/4] Pade rational tanh(x) for x >= 0 (O(x^11) small-argument match, <0.14% max error, 0 exp calls).
inline float WoterPadeTanh(float x)
{
    if (x >= 3.7f) return 1.0f;
    float x2 = x * x;
    return saturate((x * (945.0f + x2 * (105.0f + x2))) / (945.0f + x2 * (420.0f + 15.0f * x2)));
}

// Physical dispersive phase rate (UV cycles/sec) for spatial tiling (cycles/m) and basin depth H (m).
inline float WoterDispersiveUvRate(float cyclesPerMeter, float depthMeters, float waveSpeedScale)
{
    if (abs(waveSpeedScale) <= 1e-5f) return 0.0f;
    float k = max(cyclesPerMeter * WOTER_ANIM_TWO_PI, 0.05f);
    float cPhase = sqrt(((WOTER_ANIM_GRAVITY / k) + WOTER_ANIM_SIGMA_RHO * k)
                        * WoterPadeTanh(k * max(depthMeters, 0.05f)));
    return cPhase * cyclesPerMeter * 0.085f * waveSpeedScale;
}

// Forward-rotates world XZ into a wave train's propagation frame (+X = wave travel axis).
inline float2 WoterWorldToWaveFrame(float2 worldXz, float2 dirCosSin)
{
    return float2(
        worldXz.x * dirCosSin.x + worldXz.y * dirCosSin.y,
       -worldXz.x * dirCosSin.y + worldXz.y * dirCosSin.x);
}

// Chain-rule un-rotation of decoded LUT slope (dh/du, dh/dv) back into world (dh/dx, dh/dz).
inline half2 WoterWaveSlopeToWorld(half2 lutSlope, half2 dirCosSin)
{
    return half2(
        lutSlope.x * dirCosSin.x - lutSlope.y * dirCosSin.y,
        lutSlope.x * dirCosSin.y + lutSlope.y * dirCosSin.x);
}

inline void ComputeWoterOctaveDirectors(
    float windAngleDeg,
    half enableWind,
    out float2 d1,
    out float2 d2,
    out float2 d3)
{
    if (enableWind <= 0.5h)
    {
        // Zero-momentum 120-degree triad (d1 + d2 + d3 == 0): isotropic standing/bobbing waves with no wind drift.
        d1 = float2(1.0f, 0.0f);
        d2 = float2(-0.5f, 0.8660254f);
        d3 = float2(-0.5f, -0.8660254f);
        return;
    }

    float rad = windAngleDeg * (WOTER_ANIM_PI / 180.0f);
    d1 = float2(cos(rad), sin(rad));
    // +31 deg and -39 deg spread angles create realistic multi-directional intersecting wave pockets
    const float2 kSpread2 = float2(0.8571673f, 0.5150381f);
    const float2 kSpread3 = float2(0.7771460f, -0.6293204f);
    d2 = float2(d1.x * kSpread2.x - d1.y * kSpread2.y, d1.x * kSpread2.y + d1.y * kSpread2.x);
    d3 = float2(d1.x * kSpread3.x - d1.y * kSpread3.y, d1.x * kSpread3.y + d1.y * kSpread3.x);
}

// Runs in the VERTEX shader (once per vertex instead of millions of fragments):
// rotates UVs into each octave's travel frame and advances .x by frac(rate * t) when animated.
inline WoterAnimatedUvs ComputeAnimatedSurfaceUvs(
    float2 worldXz,
    float waveTiling,
    float timeSec,
    float waveSpeed,
    float basinDepth,
    float windAngleDeg,
    half enableWind)
{
    WoterAnimatedUvs o;
    bool hasWind = enableWind > 0.5h;
    #if defined(_WOTER_ANIMATION_ON)
        float2 d1, d2, d3;
        ComputeWoterOctaveDirectors(windAngleDeg, enableWind, d1, d2, d3);

        float scale2 = hasWind ? 2.37f : 1.13f;
        float scale3 = hasWind ? 4.73f : 2.29f;

        float r1 = WoterDispersiveUvRate(waveTiling, basinDepth, waveSpeed);
        float r2 = WoterDispersiveUvRate(waveTiling * scale2, basinDepth, waveSpeed);
        float r3 = WoterDispersiveUvRate(waveTiling * scale3, basinDepth, waveSpeed);

        float2 uv1 = WoterWorldToWaveFrame(worldXz * waveTiling, d1);
        uv1.x -= frac(r1 * timeSec);

        float2 uv2 = WoterWorldToWaveFrame(worldXz * (waveTiling * scale2), d2) + float2(0.31f, 0.73f);
        uv2.x -= frac(r2 * timeSec);

        float2 uv3 = WoterWorldToWaveFrame(worldXz * (waveTiling * scale3), d3) + float2(0.67f, 0.19f);
        uv3.x -= frac(r3 * timeSec);

        o.uv12 = float4(uv1, uv2);
        o.uv3 = uv3;
    #else
        float rad = hasWind ? (windAngleDeg * (WOTER_ANIM_PI / 180.0f)) : 0.0f;
        float2 d1 = float2(cos(rad), sin(rad));
        float2 uv1 = WoterWorldToWaveFrame(worldXz * waveTiling, d1);
        float2 uv2 = WoterWorldToWaveFrame(worldXz * (waveTiling * 2.73f), d1) + float2(0.37f, 0.61f);
        o.uv12 = float4(uv1, uv2);
        o.uv3 = float2(0.0f, 0.0f);
    #endif
    return o;
}

// Runs in the FRAGMENT shader: 3 dispersive + orbital-warped LUT taps when animated, 2 static taps when off.
inline void SampleAnimatedSurfaceLut(
    sampler2D lut,
    WoterAnimatedUvs uvs,
    float windAngleDeg,
    half enableWind,
    half maxSlope,
    half orbitalWarp,
    out half2 outWorldSlope,
    out half outHeight)
{
    bool hasWind = enableWind > 0.5h;
    #if defined(_WOTER_ANIMATION_ON)
        float2 d1, d2, d3;
        ComputeWoterOctaveDirectors(windAngleDeg, enableWind, d1, d2, d3);

        half4 s1 = tex2D(lut, uvs.uv12.xy);
        half2 slope1 = WoterWaveSlopeToWorld(DecodeWoterSlope(s1.rg, maxSlope), (half2)d1);

        // Small-angle Stokes orbital advection warps shorter harmonics across primary swell crests.
        float2 warp = (float2)(slope1 * (orbitalWarp * (hasWind ? 0.085h : 0.045h)));

        half4 s2 = tex2D(lut, uvs.uv12.zw - warp);
        half2 slope2 = WoterWaveSlopeToWorld(DecodeWoterSlope(s2.rg, maxSlope), (half2)d2);

        half4 s3 = tex2D(lut, uvs.uv3 - warp * 1.35f);
        half2 slope3 = WoterWaveSlopeToWorld(DecodeWoterSlope(s3.rg, maxSlope), (half2)d3);

        // Balanced 120-deg triad weights preserve identical RMS wave sparkle with zero net drift when wind is off.
        outWorldSlope = hasWind
            ? (slope1 + slope2 * 0.32h + slope3 * 0.13h)
            : (slope1 * 0.62h + slope2 * 0.60h + slope3 * 0.56h);
        outHeight = hasWind
            ? saturate(s1.b * 0.65h + s2.b * 0.24h + s3.b * 0.11h)
            : saturate((s1.b + s2.b + s3.b) * 0.3333h);
    #else
        float rad = hasWind ? (windAngleDeg * (WOTER_ANIM_PI / 180.0f)) : 0.0f;
        half2 d1 = half2(cos(rad), sin(rad));

        half4 s1 = tex2D(lut, uvs.uv12.xy);
        half4 s2 = tex2D(lut, uvs.uv12.zw);
        half2 localSlope = DecodeWoterSlope(s1.rg, maxSlope) + DecodeWoterSlope(s2.rg, maxSlope) * 0.38h;

        outWorldSlope = WoterWaveSlopeToWorld(localSlope, d1);
        outHeight = saturate(s1.b * 0.72h + s2.b * 0.28h);
    #endif
}

// Dual-octave dispersive + Snell-warped caustic interference when animated; single-train ray-traced when static.
inline half3 SampleAnimatedFloorCaustics(
    sampler2D lut,
    float2 rayProjXz,
    float waveTiling,
    float timeSec,
    float waveSpeed,
    float basinDepth,
    float windAngleDeg,
    half enableWind,
    float2 sunHoriz,
    half maxSlope,
    half maxCaustic,
    half intensity,
    half dispersion)
{
    float2 disp = sunHoriz * (float)dispersion;
    bool hasWind = enableWind > 0.5h;

    #if defined(_WOTER_ANIMATION_ON)
        float2 d1, d2, d3;
        ComputeWoterOctaveDirectors(windAngleDeg, enableWind, d1, d2, d3);
        if (!hasWind)
        {
            // Counter-propagating caustic train undulates focal webs in place without sideways drift.
            d2 = float2(-0.8660254f, 0.5f);
        }

        float scale2 = hasWind ? 1.41f : 1.08f;
        float r1 = WoterDispersiveUvRate(waveTiling, basinDepth, waveSpeed);
        float r2 = WoterDispersiveUvRate(waveTiling * scale2, basinDepth, waveSpeed);

        float2 uv1 = WoterWorldToWaveFrame(rayProjXz * waveTiling, d1);
        uv1.x -= frac(r1 * timeSec);

        half4 center1 = tex2D(lut, uv1);
        half2 slope1 = DecodeWoterSlope(center1.rg, maxSlope);
        float2 snellWarp = (float2)(slope1 * 0.055h);

        float2 uv2 = WoterWorldToWaveFrame(rayProjXz * (waveTiling * scale2), d2) + float2(0.41f, 0.29f) - snellWarp;
        uv2.x -= frac(r2 * timeSec);

        half3 c1 = half3(
            DecodeWoterCaustic(tex2D(lut, uv1 + disp).a, maxCaustic),
            DecodeWoterCaustic(center1.a, maxCaustic),
            DecodeWoterCaustic(tex2D(lut, uv1 - disp).a, maxCaustic));

        half3 c2 = half3(
            DecodeWoterCaustic(tex2D(lut, uv2 + disp).a, maxCaustic),
            DecodeWoterCaustic(tex2D(lut, uv2).a, maxCaustic),
            DecodeWoterCaustic(tex2D(lut, uv2 - disp).a, maxCaustic));

        half3 blended = abs(waveSpeed) > 1e-4f
            ? (0.40h * (c1 + c2) + 0.60h * sqrt(max(c1 * c2, 0.0h)) * 1.22h)
            : c1;
    #else
        float rad = hasWind ? (windAngleDeg * (WOTER_ANIM_PI / 180.0f)) : 0.0f;
        float2 d1 = float2(cos(rad), sin(rad));
        float2 uv1 = WoterWorldToWaveFrame(rayProjXz * waveTiling, d1);
        half3 blended = half3(
            DecodeWoterCaustic(tex2D(lut, uv1 + disp).a, maxCaustic),
            DecodeWoterCaustic(tex2D(lut, uv1).a, maxCaustic),
            DecodeWoterCaustic(tex2D(lut, uv1 - disp).a, maxCaustic));
    #endif

    half3 rawCaustic = max(blended - 0.62h, 0.0h) * intensity;
    return rawCaustic / (1.0h + rawCaustic * 0.38h);
}

#endif
