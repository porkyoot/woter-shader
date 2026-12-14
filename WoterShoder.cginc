// WoterShoder.cginc — Shared water math (waves, ripples, lighting, Fresnel, reflections)

#ifndef WOTER_SHODER_INCLUDED
#define WOTER_SHODER_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"

#ifndef WOTER_WAVE_COUNT
    #define WOTER_WAVE_COUNT 3
#endif

static const float WG   = 9.81;
static const float WTAU = 6.283185;

// ── Uniforms ───────────────────────────────────────────────────
fixed4 _WaterColor;
float  _Opacity;

float  _WaveAmplitude;
float  _WaveScale;
float  _WaveSpeed;
float4 _WindDir;
float  _WindStrength;
float  _Viscosity;

float  _ReflStrength;
float  _FresnelBias;
float  _FresnelScale;
float  _FresnelPow;

float4 _SpecularColor;
float  _SpecularPower;
float  _SpecularStrength;

#if defined(_USE_DEPTH) || defined(_USE_FOAM) || defined(_USE_SSR)
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
#endif

#ifdef _USE_DEPTH
float4 _DeepColor;
float  _DepthRange;
float  _DepthEdgeFade;
#endif

#ifdef _USE_FOAM
float4 _FoamColor;
float  _FoamCrestThreshold;
float  _FoamCrestRange;
float  _IntersectionRange;
float  _IntersectionStrength;
#endif

#if defined(_USE_REFRACTION) || defined(_USE_SSR)
sampler2D _WoterGrabTex;
#endif

#ifdef _USE_REFRACTION
float _RefractionScale;
float _IOR;
#endif

#ifdef _USE_SSR
float _SSRSteps;
float _SSRStepLen;
float _SSRThickness;
#endif

// ── Gerstner Wave ──────────────────────────────────────────────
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

// ── Ripples ────────────────────────────────────────────────────
#ifdef _USE_RIPPLES

float _RippleAmplitude;
float _RippleScale;
float _RippleSpeed;

float SampleWaterNoise(float2 uv, float time, float speed, float dist)
{
    float2 p = uv;
    float2 i = p;
    float c = 0.0;
    float w = 1.0;
    float scaleFactor = max(1.0, _RippleScale);
    [unroll] for (int n = 1; n <= 2; n++)
    {
        float t = time * (1.0 + n * 0.5);
        i = p + float2(cos(t - i.y) + sin(t + i.x), sin(t - i.x) + cos(t + i.y));
        float damp = exp(-0.1 * n * speed) * exp(-0.08 * n * dist * scaleFactor);
        c += sin(length(i)) * w * damp;
        p *= 2.1;
        w *= 0.45;
    }
    return c;
}

float2 CalculateRippleNoiseGradient(float2 uv, float time, float3 worldPos)
{
    float dist = distance(_WorldSpaceCameraPos, worldPos);
    float scaleFactor = max(1.0, _RippleScale);
    float eps = 0.02 + dist * 0.008 * scaleFactor;
    float2 coord = uv * 2.0 * _RippleScale;
    float h  = SampleWaterNoise(coord, time, _RippleSpeed, dist);
    float hx = SampleWaterNoise(coord + float2(eps, 0.0), time, _RippleSpeed, dist);
    float hz = SampleWaterNoise(coord + float2(0.0, eps), time, _RippleSpeed, dist);
    float fade = saturate(1.0 - dist * 0.065);
    return float2(hx - h, hz - h) * (_RippleAmplitude * fade * 0.04 / eps);
}

#endif // _USE_RIPPLES

// ── Reflection Probe ───────────────────────────────────────────
float3 SampleReflectionProbe(float3 reflDir)
{
    float4 env = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflDir);
    return DecodeHDR(env, unity_SpecCube0_HDR);
}

// ── Fresnel ────────────────────────────────────────────────────
// Schlick: bias = min reflectivity (R0), scale = max reflectivity, pw = transition sharpness
half CalculateFresnel(float NdotV, float bias, float scale, float pw)
{
    return bias + (scale - bias) * pow(1.0 - NdotV, pw);
}

// Cheap x² approximation for mobile
half CalculateFresnelCheap(float NdotV, float bias, float scale)
{
    float f = 1.0 - NdotV;
    return bias + (scale - bias) * f * f;
}

// ── Lighting ───────────────────────────────────────────────────
float3 CalculateWaterLighting(float3 n, float3 l, float3 lightColor)
{
    float3 ambient = ShadeSH9(float4(n, 1.0));
    float  NdotL   = dot(n, l) * 0.5 + 0.5;
    return max(ambient + NdotL * lightColor, 0.08);
}

#endif // WOTER_SHODER_INCLUDED
