// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder.cginc — Shared water physics & modular helpers  ║
// ║  Approximative real-world fluid dynamics, dirt cheap on GPU  ║
// ║  Enforces Single Responsibility Principle (SRP) & DRY style   ║
// ╚═══════════════════════════════════════════════════════════════╝

#ifndef WOTER_SHODER_INCLUDED
#define WOTER_SHODER_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"

// ── Config ─────────────────────────────────────────────────────
#ifndef WOTER_WAVE_COUNT
    #define WOTER_WAVE_COUNT 3
#endif

static const float WG   = 9.81;     // gravitational acceleration (m/s²)
static const float WTAU = 6.283185; // 2π

// ── Unified Uniform Declarations (DRY) ─────────────────────────
fixed4 _WaterColor;     // Base Color (used as Shallow Color when depth is enabled)
float  _Opacity;

float  _WaveAmplitude;  // artist multiplier on wave height
float  _WaveScale;      // artist multiplier on wavelength
float  _WaveSpeed;      // artist multiplier on animation speed
float4 _WindDir;
float  _WindStrength;
float  _Viscosity;

fixed4 _DeepColor;
float  _DepthStrength;

float  _ReflStrength;
float  _FresnelPow;
float  _UseRipples;

float  _DetailAmplitude;
float  _DetailScale;
float  _DetailSpeed;

// ── Gerstner Wave Physics ──────────────────────────────────────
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

// ── Procedural Pool Noise Ripples helper (Centimeter Scale) ────
// Warps coordinates recursively using trigonometric cross-feedback (fBm)
// This simulates hundreds of overlapping wave frequencies naturally and dynamically.
float SampleWaterNoise(float2 uv, float time, float speed, float dist)
{
    float2 p = uv;
    float2 i = p;
    float c = 0.0;
    float w = 1.0;
    
    // Scale damping with detail scale to suppress aliasing when waves are tiny/frequent
    float scaleFactor = max(1.0, _DetailScale);
    
    [unroll] for (int n = 1; n <= 2; n++) // 2 iterations: 50% faster, highly optimized
    {
        float t = time * (1.0 + n * 0.5);
        i = p + float2(cos(t - i.y) + sin(t + i.x), sin(t - i.x) + cos(t + i.y));
        
        // Dynamic low-pass damping: suppresses high-frequency octaves at high speeds and further distances
        float damp = exp(-0.1 * n * speed) * exp(-0.08 * n * dist * scaleFactor);
        c += sin(length(i)) * w * damp;
        
        p *= 2.1;  // wider gap for 2 octaves
        w *= 0.45; // amplitude decay
    }
    return c;
}

float2 CalculateDetailNoiseGradient(float2 uv, float time, float3 worldPos)
{
    float dist = distance(_WorldSpaceCameraPos, worldPos);
    
    // Wider distance-scaled epsilon (widens filter kernel to smooth out gradients at a distance)
    float scaleFactor = max(1.0, _DetailScale);
    float eps = 0.02 + dist * 0.008 * scaleFactor;
    
    float2 coord = uv * 2.0 * _DetailScale;
    
    float h  = SampleWaterNoise(coord, time, _DetailSpeed, dist);
    float hx = SampleWaterNoise(coord + float2(eps, 0.0), time, _DetailSpeed, dist);
    float hz = SampleWaterNoise(coord + float2(0.0, eps), time, _DetailSpeed, dist);
    
    // Faster distance fade: smoothly transitions micro ripples to flat surface by 15 meters
    float fade = saturate(1.0 - dist * 0.065); 
    
    return float2(hx - h, hz - h) * (_DetailAmplitude * fade * 0.04 / eps);
}

float3 SampleReflectionProbe(float3 reflDir)
{
    float4 env = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflDir);
    return DecodeHDR(env, unity_SpecCube0_HDR);
}

// ── Beer-Lambert Absorption ────────────────────────────────────
float3 BeerAbsorb(float3 shallow, float3 deep, float depth, float str)
{
    return lerp(shallow, deep, saturate(1.0 - exp(-depth * str)));
}

// ── Schlick Fresnel Curves ─────────────────────────────────────
float CalculateFresnel(float3 n, float3 v, float pw)
{
    return pow(1.0 - saturate(dot(n, v)), pw);
}

float CalculateFresnelQuest(float3 n, float3 v)
{
    float f = 1.0 - saturate(dot(n, v));
    return f * f; // Cheap x² approximation
}

// ── Dynamic Lighting Model ─────────────────────────────────────
float3 CalculateWaterLighting(float3 n, float3 l, float3 lightColor)
{
    float3 ambient = ShadeSH9(float4(n, 1.0));
    float  NdotL   = dot(n, l) * 0.5 + 0.5; // Half-Lambert
    return max(ambient + NdotL * lightColor, 0.08);
}

// ── Parametric Point-Source Ripples ─────────────────────────────
#if defined(WOTER_RIPPLES) || defined(_USE_DYNAMICS)

#ifndef WOTER_MAX_RIPPLES
    #define WOTER_MAX_RIPPLES 8
#endif

float4 _RippleSources[WOTER_MAX_RIPPLES]; // xy = pos, z = birth time, w = amp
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
        float live = step(0.01, t) * step(t, 8.0) * step(i + 0.5, (float)_RippleCount);

        float2 dv   = xz - _RippleSources[i].xy;
        float  dist = length(dv) + 0.01;
        float2 dhat = dv / dist;

        float decay = exp(-(visc * rk * rk + 0.4) * t);
        float sprd  = rsqrt(max(dist, 0.3));
        float phase = rk * dist - rw * t;
        float s, c;
        sincos(phase, s, c);

        r.height += live * amp * sprd * decay * s;
        r.grad   += live * amp * sprd * decay * rk * c * dhat;
    }
    return r;
}
#endif // WOTER_RIPPLES

#endif // WOTER_SHODER_INCLUDED
