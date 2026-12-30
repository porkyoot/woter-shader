#ifndef WOTER_DYNAMIC_DISPLACEMENT_INCLUDED
#define WOTER_DYNAMIC_DISPLACEMENT_INCLUDED

// =============================================================================
// WoterShoder Unified Dynamic LUT Consumer Interface (1-Tap Per Pixel!)
// Reads the pre-derived dynamic wave LUT bound globally by WoterDynamicWaveField:
//   R : dynamic world-space dh/dx slope
//   G : dynamic world-space dh/dz slope
//   B : dynamic wave elevation h in [-1, 1]
// Smooth 8.5% UV border feather guarantees zero sharp seams on walls, floors, or water edges.
// =============================================================================

sampler2D _WoterDynamicLut;
float4 _WoterDynamicBounds; // (minX, minZ, invSizeX, invSizeZ)
half _WoterDynamicFade;     // 0 when sleeping/uninitialized, 1 when active

inline bool TryComputeWoterDynamicUv(float2 worldXz, out float2 poolUv, out half borderFade)
{
    poolUv = (worldXz - _WoterDynamicBounds.xy) * _WoterDynamicBounds.zw;
    borderFade = 0.0h;
    if (_WoterDynamicFade <= 1e-4h
        || _WoterDynamicBounds.z <= 1e-6f
        || _WoterDynamicBounds.w <= 1e-6f
        || poolUv.x <= 0.0f || poolUv.x >= 1.0f
        || poolUv.y <= 0.0f || poolUv.y >= 1.0f)
    {
        return false;
    }

    float edgeDist = min(min(poolUv.x, 1.0f - poolUv.x), min(poolUv.y, 1.0f - poolUv.y));
    borderFade = (half)smoothstep(0.0f, 0.085f, edgeDist);
    return borderFade > 1e-4h;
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
        half borderFade;
        if (strength > 1e-4h && TryComputeWoterDynamicUv(worldXz, poolUv, borderFade))
        {
            half4 d = tex2D(_WoterDynamicLut, poolUv);
            half scale = strength * _WoterDynamicFade * borderFade;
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
        half borderFade;
        if (vertexHeightScale > 1e-4h && TryComputeWoterDynamicUv(worldXz, poolUv, borderFade))
        {
            float h = tex2Dlod(_WoterDynamicLut, float4(poolUv, 0.0f, 0.0f)).b;
            return h * (float)(vertexHeightScale * _WoterDynamicFade * borderFade);
        }
    #endif
    return 0.0f;
}

#endif
