#ifndef WOTER_LIGHTING_INCLUDED
#define WOTER_LIGHTING_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
#include "WoterDistortionLut.cginc"

// =============================================================================
// WoterShoder Unified Built-in RP Lighting (PC VR & Meta Quest)
// Supports:
//   1. Primary Realtime / Mixed Sun (ForwardBase _WorldSpaceLightPos0 + Shadows)
//   2. Secondary Realtime Suns, Spotlights & Point Lights (ForwardAdd)
//   3. Baked Lightmaps + Directional Lightmaps (LIGHTMAP_ON / DIRLIGHTMAP_COMBINED)
//   4. Baked Light Probes / Skybox Spherical Harmonics (ShadeSH9 + L1 dominant dir)
//   5. Reflection Probes / Skybox Cubemap (unity_SpecCube0) + Mie Circumsolar Lobe
// =============================================================================

struct WoterSurfaceInput
{
    float3 worldPos;
    float2 waveUv;
    half3 geomNormal;
    half3 normal;
    half3 viewDir;
    half waveHeight;
    half fresnel;
    bool frontFace;
};

inline half3 ExtractDominantShDirection()
{
    half3 shDir = unity_SHAr.xyz * 0.2126h + unity_SHAg.xyz * 0.7152h + unity_SHAb.xyz * 0.0722h;
    half lenSq = dot(shDir, shDir);
    return lenSq > 1e-5h ? (shDir * rsqrt(lenSq)) : half3(0.0h, 1.0h, 0.0h);
}

inline half3 SampleWoterEnvironmentReflection(
    half3 reflDir,
    half roughness,
    half3 horizonFallback,
    half3 zenithFallback)
{
    half skyElev = sqrt(saturate(reflDir.y + 0.08h));
    half3 analyticSky = lerp(horizonFallback, zenithFallback, skyElev);

    #if defined(UNITY_PASS_FORWARDBASE)
        half mip = roughness * 5.0h;
        half4 rawCube = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflDir, mip);
        half3 probeRgb = DecodeHDR(rawCube, unity_SpecCube0_HDR);
        half probeLum = dot(probeRgb, half3(0.2126h, 0.7152h, 0.0722h));
        return probeLum > 1e-4h
            ? lerp(probeRgb, probeRgb * analyticSky * 1.45h, 0.45h)
            : (analyticSky * max(half3(0.08h, 0.08h, 0.10h), ShadeSH9(half4(0.0h, 1.0h, 0.0h, 1.0h))));
    #else
        return analyticSky;
    #endif
}

inline void EvaluateWoterBakedGi(
    float2 lightmapUv,
    half3 worldNormal,
    out half3 bakedIrradiance,
    out half3 bakedDomDir)
{
    #if defined(LIGHTMAP_ON)
        half4 lmTex = UNITY_SAMPLE_TEX2D(unity_Lightmap, lightmapUv);
        half3 lmColor = DecodeLightmap(lmTex);
        #if defined(DIRLIGHTMAP_COMBINED)
            fixed4 lmDirTex = UNITY_SAMPLE_TEX2D_SAMPLER(unity_LightmapInd, unity_Lightmap, lightmapUv);
            bakedIrradiance = DecodeDirectionalLightmap(lmColor, lmDirTex, worldNormal);
            half3 rawDir = lmDirTex.xyz * 2.0h - 1.0h;
            half dirLenSq = dot(rawDir, rawDir);
            bakedDomDir = dirLenSq > 1e-4h ? (rawDir * rsqrt(dirLenSq)) : half3(0.0h, 1.0h, 0.0h);
        #else
            bakedIrradiance = lmColor;
            bakedDomDir = half3(0.0h, 1.0h, 0.0h);
        #endif
    #else
        bakedIrradiance = max(half3(0.0h, 0.0h, 0.0h), ShadeSH9(half4(worldNormal, 1.0h)));
        bakedDomDir = ExtractDominantShDirection();
    #endif
}

// Evaluates direct light response:
//   - 3D wave-slope directional diffuse contrast (visible from all camera angles, incl. straight down)
//   - Backlit wave-crest turquoise subsurface forward scattering
//   - Broad circumsolar Mie sky-reflection lobe on grazing wave facets
//   - Crisp FP32 GGX microfacet specular glitter column with Kaplanyan geometric AA
inline half4 EvaluateWoterDirectLight(
    WoterSurfaceInput s,
    float3 lightDir,
    half3 lightColor,
    half3 baseBodyRgb,
    half3 crestRgb,
    half crestStrength,
    half glintIntensity,
    half roughness)
{
    half lightLum = dot(lightColor, half3(0.2126h, 0.7152h, 0.0722h));
    if (lightLum <= 1e-5h)
    {
        return half4(0.0h, 0.0h, 0.0h, 0.0h);
    }

    half3 l = (half3)lightDir;
    half aboveHorizon = smoothstep(-0.08h, 0.12h, l.y);

    // Per-wave slope shading against 3D light azimuth/elevation.
    half rawSlopeDot = dot(s.normal, l);
    half rawGeomDot = dot(s.geomNormal, l);
    half slopeShade = saturate(rawSlopeDot * 0.70h + 0.30h);
    half slopeDelta = (rawSlopeDot - rawGeomDot) * 1.35h;

    // Backlit subsurface turquoise glow through wave crests.
    half backScatter = pow(saturate(dot(s.viewDir, -l + s.normal * 0.55h)), 3.0h);
    half crestMask = smoothstep(0.32h, 0.92h, s.waveHeight);
    half sssFactor = (backScatter * 0.75h + crestMask * saturate(slopeShade + slopeDelta) * 0.55h) * crestStrength;

    half3 diffuseAndSss = (baseBodyRgb * saturate(slopeShade * 0.85h + slopeDelta * 0.55h) + crestRgb * sssFactor)
                        * lightColor * aboveHorizon;

    half specAlpha = 0.0h;
    half3 reflAndGlint = half3(0.0h, 0.0h, 0.0h);
    if (s.frontFace)
    {
        // Broad circumsolar Mie sky glow reflected by wave facets oriented toward the light's azimuth.
        half3 reflDir = reflect(-s.viewDir, s.normal);
        half mieAlign = saturate(dot(reflDir, l));
        half mieGlow = pow(mieAlign, 5.0h) * s.fresnel * 0.38h * aboveHorizon;

        half ggxGlint = 0.0h;
        if (glintIntensity > 0.001h && aboveHorizon > 0.001h)
        {
            float uvFootprint = fwidth(s.waveUv.x) + fwidth(s.waveUv.y);
            float aaRoughness = saturate((float)roughness + uvFootprint * 0.45f);
            half spec = EvaluateWaterGgxSpecular((float3)s.normal, (float3)s.viewDir, lightDir, aaRoughness)
                      * (0.14h + 0.86h * s.fresnel) * glintIntensity * aboveHorizon;
            ggxGlint = spec / (1.0h + spec * 0.50h);
            specAlpha = saturate(spec * 0.38h);
        }

        reflAndGlint = (mieGlow + ggxGlint) * lightColor;
    }

    return half4(diffuseAndSss + reflAndGlint, specAlpha);
}

// Underwater looking-up direct light solver (~12 ALU ops, 0 texture taps, 0 cost when above water):
//   - Snell-refracted transmitted solar beam & wave glints inside Snell's Window (weighted by 1 - fresnel, zero white border!)
//   - Azimuthal wave-slope subsurface scatter & seabed-bounce illumination on the TIR canopy
inline half4 EvaluateWoterUnderwaterLight(
    WoterSurfaceInput s,
    float3 lightDir,
    half3 lightColor,
    half3 downAlbedo,
    half3 tirAlbedo,
    half rcpWaterIor,
    half glintIntensity,
    half roughness)
{
    half lightLum = dot(lightColor, half3(0.2126h, 0.7152h, 0.0722h));
    if (lightLum <= 1e-5h)
    {
        return half4(0.0h, 0.0h, 0.0h, 0.0h);
    }

    // s.normal points downward toward submerged camera; upNormal points +Y into air.
    half3 upNormal = -s.normal;
    half3 l = (half3)lightDir;
    half aboveHorizon = smoothstep(-0.08h, 0.14h, l.y);
    half transmittance = 1.0h - s.fresnel;

    // 1. Azimuthal wave-slope scatter & sunlit seabed bounce reflected off the TIR underside.
    half waveSunFacing = saturate(dot(upNormal, l) * 0.65h + 0.35h);
    half slopeRelief = (dot(upNormal, l) - dot(-s.geomNormal, l)) * 1.15h;
    half3 bodyLit = lerp(downAlbedo, tirAlbedo, s.fresnel)
                  * saturate(waveSunFacing * 0.75h + slopeRelief * 0.45h)
                  * lightColor * aboveHorizon;

    // 2. Snell's Law transmitted sun beam refracting from air (n=1) into water (n=1.333) through ripples.
    float3 refractedDown = refract(-normalize(lightDir), (float3)upNormal, (float)rcpWaterIor);
    float cosBeam = saturate(dot((float3)s.viewDir, -refractedDown));

    half mieTransmit = pow((half)cosBeam, 7.0h) * 0.42h * transmittance * aboveHorizon;
    half ggxTransmit = 0.0h;
    half glintAlpha = 0.0h;

    if (glintIntensity > 0.001h && transmittance > 0.01h && aboveHorizon > 0.001h)
    {
        float uvFootprint = fwidth(s.waveUv.x) + fwidth(s.waveUv.y);
        float aaRough = saturate((float)roughness + uvFootprint * 0.45f);
        float a = max(aaRough * aaRough, 0.002f);
        float a2 = a * a;
        float denom = cosBeam * cosBeam * (a2 - 1.0f) + 1.0f;
        float d = a2 / max(3.14159265f * denom * denom, 1e-7f);
        half spec = (half)(d * 0.16f) * transmittance * glintIntensity * aboveHorizon;
        ggxTransmit = spec / (1.0h + spec * 0.55h);
        glintAlpha = saturate(spec * 0.42h);
    }

    half3 transmittedBeam = (mieTransmit + ggxTransmit) * lightColor;
    return half4(bodyLit + transmittedBeam, glintAlpha);
}

#endif
