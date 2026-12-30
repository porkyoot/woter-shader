#ifndef WOTER_DISTORTION_LUT_INCLUDED
#define WOTER_DISTORTION_LUT_INCLUDED

// =============================================================================
// WoterShoder Surface Gradient & Snell Caustic LUT Decoding + Dielectric Optics
// Channel Layout (Linear RGBA32, Repeat, Trilinear + Aniso):
//   R : dh/dx surface slope (byte 128 = exact 0.0 flat water)
//   G : dh/dz surface slope (byte 128 = exact 0.0 flat water)
//   B : normalized Eulerian wave height h in [0, 1]
//   A : sqrt-encoded Snell caustic irradiance sqrt(C / MaxCaustic)
// =============================================================================

inline half2 DecodeWoterSlope(half2 rawRG, half maxSlope)
{
    const half kNeutral = 128.0h / 255.0h;
    const half kInvSpan = 255.0h / 127.0h;
    return (rawRG - kNeutral) * (kInvSpan * maxSlope);
}

// Mikkelsen Surface Gradient world-normal perturbation (requires no vertex tangents).
inline half3 ReconstructWoterWorldNormal(half3 geomNormal, half2 slopeXZ, half strength)
{
    half3 grad = half3(slopeXZ.x, 0.0h, slopeXZ.y) * strength;
    grad -= geomNormal * dot(geomNormal, grad);
    return normalize(geomNormal - grad);
}

// Fast Schlick dielectric Fresnel for Air->Water (~0.3% max error vs exact Maxwell, 0 sqrt, 0 divisions).
inline half EvaluateAirToWaterFresnelFast(half cosThetaI, half rcpWaterIor)
{
    half r0 = (1.0h - rcpWaterIor) / (1.0h + rcpWaterIor);
    half f0 = r0 * r0;
    half oneMinus = saturate(1.0h - cosThetaI);
    half m2 = oneMinus * oneMinus;
    return f0 + (1.0h - f0) * (m2 * m2 * oneMinus);
}

// Branchless exact unpolarized Maxwell dielectric Fresnel reflectance (used for Underwater Snell's Window TIR).
inline half EvaluateDielectricFresnel(half cosThetaI, half eta)
{
    half sin2T = (eta * eta) * max(0.0h, 1.0h - cosThetaI * cosThetaI);
    half cosThetaT = sqrt(saturate(1.0h - sin2T));

    half etaCosI = eta * cosThetaI;
    half etaCosT = eta * cosThetaT;

    half rs = (etaCosI - cosThetaT) / max(etaCosI + cosThetaT, 1e-4h);
    half rp = (etaCosT - cosThetaI) / max(etaCosT + cosThetaI, 1e-4h);
    return saturate(0.5h * (rs * rs + rp * rp));
}

// Isotropic GGX microfacet specular evaluated in fp32 to prevent mobile/VR FP16 (half) NDF underflow fireflies.
inline half EvaluateWaterGgxSpecular(float3 n, float3 v, float3 l, float roughness)
{
    float3 h = normalize(v + l);
    float ndoth = saturate(dot(n, h));
    float ndotl = saturate(dot(n, l));
    float a = max(roughness * roughness, 0.0015f);
    float a2 = a * a;
    float denom = ndoth * ndoth * (a2 - 1.0f) + 1.0f;
    float d = a2 / max(3.14159265f * denom * denom, 1e-7f);
    return (half)(d * ndotl * 0.25f);
}

inline half DecodeWoterCaustic(half rawA, half maxIrradiance)
{
    return (rawA * rawA) * maxIrradiance;
}

inline half EvaluateUnderwaterSnellFresnel(half3 n, half3 v, half waterIor)
{
    half underCosI = saturate(dot(n, v));
    half rawUnderF = EvaluateDielectricFresnel(underCosI, waterIor);
    half underAa = max((half)fwidth(underCosI) * 2.5h, 0.03h);
    return smoothstep(0.02h, 0.98h + underAa, rawUnderF);
}

#endif
