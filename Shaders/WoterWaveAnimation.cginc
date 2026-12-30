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
    half4 dir12; // xy = Octave 1 precomputed (cos,sin), zw = Octave 2 precomputed (cos,sin)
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
    out float2 d2)
{
    if (enableWind <= 0.5h)
    {
        // Opposing standing-wave pair: isotropic bobbing ripples with zero directional drift.
        d1 = float2(1.0f, 0.0f);
        d2 = float2(-0.8660254f, 0.5f);
        return;
    }

    float rad = windAngleDeg * (WOTER_ANIM_PI / 180.0f);
    d1 = float2(cos(rad), sin(rad));
    // +31 deg spread angle creates realistic intersecting wave pockets without a 3rd octave fetch.
    const float2 kSpread2 = float2(0.8571673f, 0.5150381f);
    d2 = float2(d1.x * kSpread2.x - d1.y * kSpread2.y, d1.x * kSpread2.y + d1.y * kSpread2.x);
}

// Runs in the VERTEX shader (once per vertex instead of millions of fragments):
// rotates UVs into each octave's travel frame, advances .x by frac(rate * t), and forwards directors (0 frag trig).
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
        float2 d1, d2;
        ComputeWoterOctaveDirectors(windAngleDeg, enableWind, d1, d2);

        float scale2 = hasWind ? 2.37f : 1.19f;
        float r1 = WoterDispersiveUvRate(waveTiling, basinDepth, waveSpeed);
        float r2 = WoterDispersiveUvRate(waveTiling * scale2, basinDepth, waveSpeed);

        float2 uv1 = WoterWorldToWaveFrame(worldXz * waveTiling, d1);
        uv1.x -= frac(r1 * timeSec);

        float2 uv2 = WoterWorldToWaveFrame(worldXz * (waveTiling * scale2), d2) + float2(0.31f, 0.73f);
        uv2.x -= frac(r2 * timeSec);

        o.uv12 = float4(uv1, uv2);
        o.dir12 = half4((half2)d1, (half2)d2);
    #else
        float rad = hasWind ? (windAngleDeg * (WOTER_ANIM_PI / 180.0f)) : 0.0f;
        float2 d1 = float2(cos(rad), sin(rad));
        float2 uv1 = WoterWorldToWaveFrame(worldXz * waveTiling, d1);
        float2 uv2 = WoterWorldToWaveFrame(worldXz * (waveTiling * 2.73f), d1) + float2(0.37f, 0.61f);
        o.uv12 = float4(uv1, uv2);
        o.dir12 = half4((half2)d1, (half2)d1);
    #endif
    return o;
}

// Runs in the FRAGMENT shader: 2 dispersive + orbital-warped LUT taps with zero fragment sin/cos calls.
inline void SampleAnimatedSurfaceLut(
    sampler2D lut,
    WoterAnimatedUvs uvs,
    half enableWind,
    half maxSlope,
    half orbitalWarp,
    out half2 outWorldSlope,
    out half outHeight)
{
    bool hasWind = enableWind > 0.5h;
    half2 d1 = uvs.dir12.xy;
    half2 d2 = uvs.dir12.zw;

    #if defined(_WOTER_ANIMATION_ON)
        half4 s1 = tex2D(lut, uvs.uv12.xy);
        half2 slope1 = WoterWaveSlopeToWorld(DecodeWoterSlope(s1.rg, maxSlope), d1);

        // Small-angle Stokes orbital advection warps secondary chop across primary swell crests.
        float2 warp = (float2)(slope1 * (orbitalWarp * (hasWind ? 0.085h : 0.050h)));

        half4 s2 = tex2D(lut, uvs.uv12.zw - warp);
        half2 slope2 = WoterWaveSlopeToWorld(DecodeWoterSlope(s2.rg, maxSlope), d2);

        outWorldSlope = hasWind
            ? (slope1 + slope2 * 0.42h)
            : (slope1 * 0.72h + slope2 * 0.70h);
        outHeight = hasWind
            ? saturate(s1.b * 0.68h + s2.b * 0.32h)
            : saturate((s1.b + s2.b) * 0.50h);
    #else
        half4 s1 = tex2D(lut, uvs.uv12.xy);
        half4 s2 = tex2D(lut, uvs.uv12.zw);
        half2 localSlope = DecodeWoterSlope(s1.rg, maxSlope) + DecodeWoterSlope(s2.rg, maxSlope) * 0.38h;

        outWorldSlope = WoterWaveSlopeToWorld(localSlope, d1);
        outHeight = saturate(s1.b * 0.72h + s2.b * 0.28h);
    #endif
}

struct WoterCausticWaveFrame
{
    half4 dir12;     // xy = octave 1 (cos,sin), zw = octave 2 (cos,sin)
    float2 phases12; // x = frac(r1 * t), y = frac(r2 * t)
};

// Runs ONCE per vertex for UnderwaterCausticFloor & WaterPatternProjector (0 fragment trig/sqrt/Pade).
inline WoterCausticWaveFrame ComputeCausticWaveFrame(
    float waveTiling,
    float scale2,
    float timeSec,
    float waveSpeed,
    float basinDepth,
    float windAngleDeg,
    half enableWind)
{
    WoterCausticWaveFrame f;
    bool hasWind = enableWind > 0.5h;
    #if defined(_WOTER_ANIMATION_ON)
        float2 d1, d2;
        ComputeWoterOctaveDirectors(windAngleDeg, enableWind, d1, d2);
        f.dir12 = half4((half2)d1, (half2)d2);
        f.phases12 = float2(
            frac(WoterDispersiveUvRate(waveTiling, basinDepth, waveSpeed) * timeSec),
            frac(WoterDispersiveUvRate(waveTiling * scale2, basinDepth, waveSpeed) * timeSec));
    #else
        float rad = hasWind ? (windAngleDeg * (WOTER_ANIM_PI / 180.0f)) : 0.0f;
        half2 d1 = half2(cos(rad), sin(rad));
        f.dir12 = half4(d1, d1);
        f.phases12 = float2(0.0f, 0.0f);
    #endif
    return f;
}

// Fast 3-tap (animated) / 2-tap (static) floor caustic sampler: zero fragment sin/cos/sqrt/Pade.
inline half3 SampleAnimatedFloorCausticsFast(
    sampler2D lut,
    float2 rayProjXz,
    float waveTiling,
    WoterCausticWaveFrame frame,
    float waveSpeed,
    half enableWind,
    float2 sunHoriz,
    half maxSlope,
    half maxCaustic,
    half intensity,
    half dispersion)
{
    float2 disp = sunHoriz * (float)dispersion;
    float2 d1 = (float2)frame.dir12.xy;
    float2 uv1 = WoterWorldToWaveFrame(rayProjXz * waveTiling, d1);

    #if defined(_WOTER_ANIMATION_ON)
        bool hasWind = enableWind > 0.5h;
        float scale2 = hasWind ? 1.41f : 1.08f;
        uv1.x -= frame.phases12.x;

        half4 center1 = tex2D(lut, uv1);
        half2 slope1 = DecodeWoterSlope(center1.rg, maxSlope);
        float2 snellWarp = (float2)(slope1 * 0.055h);

        // Single prismatic offset tap reconstructs R/G/B dispersion cleanly at 50% lower texture bandwidth.
        half c1G = DecodeWoterCaustic(center1.a, maxCaustic);
        half c1R = DecodeWoterCaustic(tex2D(lut, uv1 + disp).a, maxCaustic);
        half c1B = max(2.0h * c1G - c1R, 0.0h);
        half3 c1 = half3(c1R, c1G, c1B);

        float2 uv2 = WoterWorldToWaveFrame(rayProjXz * (waveTiling * scale2), (float2)frame.dir12.zw)
                   + float2(0.41f, 0.29f) - snellWarp;
        uv2.x -= frame.phases12.y;
        half c2 = DecodeWoterCaustic(tex2D(lut, uv2).a, maxCaustic);

        half3 blended = abs(waveSpeed) > 1e-4f
            ? (0.48h * (c1 + c2) + 0.34h * (c1 * c2))
            : c1;
    #else
        half c1G = DecodeWoterCaustic(tex2D(lut, uv1).a, maxCaustic);
        half c1R = DecodeWoterCaustic(tex2D(lut, uv1 + disp).a, maxCaustic);
        half3 blended = half3(c1R, c1G, max(2.0h * c1G - c1R, 0.0h));
    #endif

    half3 rawCaustic = max(blended - 0.62h, 0.0h) * intensity;
    return rawCaustic / (1.0h + rawCaustic * 0.38h);
}

#endif
