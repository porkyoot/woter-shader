#ifndef WOTER_DYNAMIC_DISPLACEMENT_INCLUDED
#define WOTER_DYNAMIC_DISPLACEMENT_INCLUDED

// =============================================================================
// WoterShoder Unified Dynamic LUT Consumer Interface (1-Tap Per Pixel!)
// Reads the pre-derived dynamic wave LUT bound globally by WoterDynamicWaveField:
//   R : dynamic world-space dh/dx slope
//   G : dynamic world-space dh/dz slope
//   B : dynamic wave elevation h in [-1, 1]
//   A : analytical Laplacian caustic focus modulation (-kappa * Laplacian(h))
// Compiled out at zero cost when _WOTER_DYNAMIC_DISPLACEMENT_ON is disabled.
// =============================================================================

sampler2D _WoterDynamicLut;
float4 _WoterDynamicBounds; // (minX, minZ, invSizeX, invSizeZ)
half _WoterDynamicFade;     // 0 when sleeping/uninitialized, 1 when active

inline bool TryComputeWoterDynamicUv(float2 worldXz, out float2 poolUv)
{
    poolUv = (worldXz - _WoterDynamicBounds.xy) * _WoterDynamicBounds.zw;
    return _WoterDynamicFade > 1e-4h
        && _WoterDynamicBounds.z > 1e-6f
        && _WoterDynamicBounds.w > 1e-6f
        && poolUv.x >= 0.0f && poolUv.x <= 1.0f
        && poolUv.y >= 0.0f && poolUv.y <= 1.0f;
}

// Fragment-stage 1-tap lookup of unified dynamic LUT overlay.
inline void SampleWoterDynamicLut(
    float2 worldXz,
    half strength,
    out half2 dynSlope,
    out half dynHeight,
    out half dynCausticMod)
{
    dynSlope = half2(0.0h, 0.0h);
    dynHeight = 0.0h;
    dynCausticMod = 0.0h;

    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        float2 poolUv;
        if (strength > 1e-4h && TryComputeWoterDynamicUv(worldXz, poolUv))
        {
            half4 d = tex2D(_WoterDynamicLut, poolUv);
            half scale = strength * _WoterDynamicFade;
            dynSlope = d.rg * scale;
            dynHeight = d.b * scale;
            // Analytical crest-focus caustic modulation derived directly from height & slope (0 extra RT pass!).
            half rawFocus = clamp(d.b * 2.20h + dot(d.rg, d.rg) * 0.65h, -0.45h, 2.50h);
            dynCausticMod = rawFocus * scale;
        }
    #endif
}

// Composites dynamic LUT slopes & bow-crest height directly into surface water shading.
inline void ApplyWoterDynamicSurface(
    float2 worldXz,
    half strength,
    inout half2 combinedSlope,
    inout half waveHeight)
{
    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        half2 dynSlope;
        half dynHeight;
        half dynCaustic;
        SampleWoterDynamicLut(worldXz, strength, dynSlope, dynHeight, dynCaustic);
        combinedSlope += dynSlope;
        waveHeight = saturate(waveHeight + dynHeight * 0.65h);
    #endif
}

// Warps caustic projection coordinates via dynamic Snell slope and returns focal brightness boost.
inline half ApplyWoterDynamicCaustics(
    float2 projXz,
    half strength,
    half warpMeters,
    inout float2 warpedXz)
{
    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        half2 dynSlope;
        half dynHeight;
        half dynCaustic;
        SampleWoterDynamicLut(projXz, strength, dynSlope, dynHeight, dynCaustic);
        warpedXz -= (float2)(dynSlope * warpMeters);
        return dynCaustic;
    #else
        return 0.0h;
    #endif
}

// Vertex-stage 1-tap elevation offset for subdivided water meshes (gracefully zero on flat quads / when sleeping).
inline float SampleWoterDynamicVertexHeight(float2 worldXz, half vertexHeightScale)
{
    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        float2 poolUv;
        if (vertexHeightScale > 1e-4h && TryComputeWoterDynamicUv(worldXz, poolUv))
        {
            float h = tex2Dlod(_WoterDynamicLut, float4(poolUv, 0.0f, 0.0f)).b;
            return h * (float)(vertexHeightScale * _WoterDynamicFade);
        }
    #endif
    return 0.0f;
}

#endif
