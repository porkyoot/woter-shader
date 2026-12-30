#ifndef WOTER_FLUID_PHYSICS_INCLUDED
#define WOTER_FLUID_PHYSICS_INCLUDED

// =============================================================================
// WoterShoder Fluid Viscosity & Dielectric IOR Coupling
// Pure-water defaults (_WaterIOR = 1.3333, _Viscosity = 1.00) evaluate to 1.0x
// identity multipliers so calibrated water appearance and GPU cost stay unchanged.
// =============================================================================

// Stokes-Lamb short-wavelength viscous chop weight (1.0 at pure water _Viscosity = 1.0).
inline half ComputeWoterViscousChopWeight(half viscosity)
{
    half v = max(viscosity, 0.20h);
    return v >= 1.0h
        ? rcp(1.0h + 0.85h * (v - 1.0h))
        : (1.0h + 0.25h * (1.0h - v));
}

// Vertex-stage wave propagation speed scaling with dynamic viscosity (1.0x at _Viscosity = 1.0).
inline float ComputeWoterViscousWaveSpeed(float baseWaveSpeed, float viscosity)
{
    float v = max(viscosity, 0.20f);
    float factor = v >= 1.0f
        ? rcp(1.0f + 0.30f * (v - 1.0f))
        : (1.0f + 0.15f * (1.0f - v));
    return baseWaveSpeed * factor;
}

// Viscous capillary micro-roughness damping (thicker liquids show a glossier surface sheen).
inline half ComputeWoterViscousRoughness(half baseRoughness, half viscosity)
{
    half v = max(viscosity, 0.20h);
    half scale = v >= 1.0h
        ? rcp(1.0h + 0.18h * (v - 1.0h))
        : (1.0h + 0.10h * (1.0h - v));
    return clamp(baseRoughness * scale, 0.015h, 0.45h);
}

// Snell refractive caustic focusing gain normalized to pure water (_WaterIOR = 1.3333 -> 1.0, 1.00 -> 0.0).
inline half ComputeWoterIorCausticGain(half waterIor)
{
    half n = clamp(waterIor, 1.00h, 2.20h);
    half bend = max(1.0h - rcp(max(n, 1.0001h)), 0.0h);
    return clamp(bend * 4.0003h, 0.0h, 2.25h);
}

// Dielectric reflected wall/ceiling bounce gain normalized to pure water (_WaterIOR = 1.3333 -> 1.0, 1.00 -> 0.0).
inline half ComputeWoterIorBounceGain(half waterIor)
{
    half n = clamp(waterIor, 1.00h, 2.20h);
    half norm = max((n - 1.0h) * 3.0003h, 0.0h);
    half gain = norm <= 1.0h ? norm : (1.0h + 0.35h * (norm - 1.0h));
    return clamp(gain, 0.0h, 1.85h);
}

#endif
