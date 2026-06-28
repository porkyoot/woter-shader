// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder.cginc — Shared water physics                   ║
// ║  Approximative real-world fluid dynamics, dirt cheap on GPU  ║
// ╚═══════════════════════════════════════════════════════════════╝

#ifndef WOTER_SHODER_INCLUDED
#define WOTER_SHODER_INCLUDED

#include "UnityCG.cginc"

// ── Config ─────────────────────────────────────────────────────
#ifndef WOTER_WAVE_COUNT
    #define WOTER_WAVE_COUNT 3
#endif

static const float WG   = 9.81;     // gravitational acceleration (m/s²)
static const float WTAU = 6.283185; // 2π

// ── Gerstner Wave ──────────────────────────────────────────────
//
// Trochoidal surface wave with analytical partial derivatives.
//
// Physics used:
//   Dispersion:  ω = √(g·k)        deep-water approximation
//   Damping:     A' = A·e^(-ν·k²)  viscosity kills short waves first
//   Steepness:   Q = S/(k·A)       prevents folding artifacts
//
// Returns displacement + tangent/binormal for normal reconstruction.

struct WaveOut { float3 offset, tangent, binormal; };

WaveOut GerstnerWave(float2 xz, float A, float wlen, float2 dir,
                     float steep, float visc, float t)
{
    WaveOut o;

    float k  = WTAU / wlen;
    float w  = sqrt(WG * k);
    float2 d = normalize(dir);

    A *= exp(-visc * k * k);
    float Q = steep / (k * A + 1e-4);

    float p = k * dot(d, xz) - w * t;
    float s, c;
    sincos(p, s, c);

    float kA = k * A;
    o.offset   = float3(Q*A*d.x*c,        A*s,        Q*A*d.y*c);
    o.tangent  = float3(-Q*kA*d.x*d.x*s,  kA*d.x*c, -Q*kA*d.x*d.y*s);
    o.binormal = float3(-Q*kA*d.x*d.y*s,  kA*d.y*c, -Q*kA*d.y*d.y*s);
    return o;
}

// ── Wave Summation ─────────────────────────────────────────────
//
// N Gerstner waves following a simplified Pierson-Moskowitz spectrum.
// Each wave: shorter, weaker, rotated — mimicking real ocean statistics.
// Wind magnitude scales amplitude & wavelength; direction steers the swell.
// _WaveAmplitude and _WaveScale multiply on top for direct artistic control.

float _WaveAmplitude; // artist multiplier on wave height
float _WaveScale;     // artist multiplier on wavelength
float _WaveSpeed;     // artist multiplier on animation speed

void SumWaves(float3 wp, float2 wdir, float wstr, float visc,
              out float3 pos, out float3 nrm)
{
    float3 T = float3(1, 0, 0);
    float3 B = float3(0, 0, 1);
    pos = wp;

    float bA = wstr * 0.06 * _WaveAmplitude;
    float bL = (wstr * 2.5 + 1.5) * _WaveScale;

    [unroll] for (int i = 0; i < WOTER_WAVE_COUNT; i++)
    {
        float r  = 1.0 / (1.0 + i * 0.7);
        float ag = (i - (WOTER_WAVE_COUNT - 1) * 0.5) * 0.55;
        float sa, ca;
        sincos(ag, sa, ca);
        float2 d = float2(wdir.x * ca - wdir.y * sa,
                          wdir.x * sa + wdir.y * ca);

        WaveOut w = GerstnerWave(wp.xz, bA * r, bL * r, d, 0.35, visc, _Time.y * _WaveSpeed);
        pos += w.offset;
        T   += w.tangent;
        B   += w.binormal;
    }
    nrm = normalize(cross(B, T));
}

// ── Beer-Lambert Absorption ────────────────────────────────────
// Exponential light decay through a participating medium.
// Different wavelengths absorb at different rates → colored water.

float3 BeerAbsorb(float3 shallow, float3 deep, float depth, float str)
{
    return lerp(shallow, deep, saturate(1.0 - exp(-depth * str)));
}

// ── Schlick Fresnel ────────────────────────────────────────────
// R(θ) ≈ R₀ + (1-R₀)(1-cosθ)^p
// Reflection strength increases at grazing angles.

float Fresnel(float3 n, float3 v, float pw)
{
    return pow(1.0 - saturate(dot(n, v)), pw);
}

// ── Parametric Point-Source Ripples ─────────────────────────────
//
// Analytical solution to the 2D wave equation for a point impulse:
//   h(r,t) = A · r^(-½) · sin(k·r - ω·t) · e^(-γ·t)
//
// The 1/√r term is geometric spreading (energy conservation).
// Damping γ = ν·k² + natural decay — viscous fluids kill ripples fast.
//
// No render texture, no extra camera — pure math.
// Pass source positions via Udon (SetGlobalVectorArray).

#ifdef WOTER_RIPPLES

#ifndef WOTER_MAX_RIPPLES
    #define WOTER_MAX_RIPPLES 8
#endif

float4 _RippleSources[WOTER_MAX_RIPPLES]; // xy = position, z = birth time, w = amplitude
int    _RippleCount;
float  _RippleStrength;

struct RippleOut { float height; float2 grad; };

RippleOut ComputeRipples(float2 xz, float visc)
{
    RippleOut r = (RippleOut)0;

    float rk = 18.0;
    float rw = sqrt(WG * rk);

    [unroll] for (int i = 0; i < WOTER_MAX_RIPPLES; i++)
    {
        float t    = _Time.y - _RippleSources[i].z;
        float amp  = _RippleSources[i].w * _RippleStrength;

        // Branchless activation — 1 when valid, 0 otherwise
        float live = step(0.01, t) * step(t, 8.0) * step(i + 0.5, (float)_RippleCount);

        float2 dv   = xz - _RippleSources[i].xy;
        float  dist = length(dv) + 0.01;
        float2 dhat = dv / dist;

        float decay = exp(-(visc * rk * rk + 0.4) * t);
        float sprd  = rsqrt(max(dist, 0.3));
        float phase = rk * dist - rw * t;
        float s, c;
        sincos(phase, s, c);

        float h  = live * amp * sprd * decay * s;
        float dH = live * amp * sprd * decay * rk * c;

        r.height += h;
        r.grad   += dH * dhat;
    }
    return r;
}

#endif // WOTER_RIPPLES
#endif // WOTER_SHODER_INCLUDED
