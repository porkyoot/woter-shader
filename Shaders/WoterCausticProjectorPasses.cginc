#ifndef WOTER_CAUSTIC_PROJECTOR_PASSES_INCLUDED
#define WOTER_CAUSTIC_PROJECTOR_PASSES_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "WoterWaveAnimation.cginc"
#include "WoterDynamicDisplacement.cginc"
#include "WoterShadows.cginc"

// WoterShoder Indoor Pool Wall & Ceiling Light Projector (Low-End PC & Quest Optimized):
// Precomputes dispersive wave directors/phases per-vertex (0 frag trig/sqrt/pow) and samples
// 2 tex2Dlod fetches per pixel with analytical slope dispersion, viscosity chop damping, and IOR bounce scaling.

UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

sampler2D _DistortionLUT;
half4 _CausticColor;
half _CausticIntensity, _ChromaticDispersion, _HeightAttenuation, _EdgeSoftness;
half _NormalCutoff, _IndoorBounceStrength, _SunInfluence;
half _LutMaxSlope, _LutMaxCaustic, _RippleStrength, _WaterIOR, _Viscosity, _EnableWind, _DynamicWaveStrength;
float _WaterSurfaceY, _WaveTiling, _WaveSpeed, _BasinDepth, _WindAngleDeg, _AnimTimeOffset;

struct WoterProjectorAppdata
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct WoterProjectorV2f
{
    float4 pos : SV_POSITION;
    float3 worldPos : TEXCOORD0;
    half4 waveDir12 : TEXCOORD3;
    float2 phases12 : TEXCOORD4;
    #if defined(_PROJECTORMODE_SURFACEOVERLAY)
        half3 worldNormal : TEXCOORD1;
    #else
        float4 screenPos : TEXCOORD1;
        float3 viewRay : TEXCOORD2;
    #endif
    UNITY_VERTEX_OUTPUT_STEREO
};

WoterProjectorV2f WoterProjectorVert(WoterProjectorAppdata v)
{
    WoterProjectorV2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(WoterProjectorV2f, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.pos = UnityObjectToClipPos(v.vertex);

    float projTiling = _WaveTiling * 0.72f;
    float scale2 = _EnableWind > 0.5h ? 1.37f : 1.09f;
    float effSpeed = ComputeWoterViscousWaveSpeed(_WaveSpeed, (float)_Viscosity);
    WoterCausticWaveFrame wf = ComputeCausticWaveFrame(
        projTiling, scale2, _Time.y + _AnimTimeOffset, effSpeed, _BasinDepth, _WindAngleDeg, _EnableWind);
    o.waveDir12 = wf.dir12;
    o.phases12 = wf.phases12;

    #if defined(_PROJECTORMODE_SURFACEOVERLAY)
        o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);
    #else
        o.screenPos = ComputeScreenPos(o.pos);
        o.viewRay = o.worldPos - _WorldSpaceCameraPos;
    #endif
    return o;
}

inline half EvaluateProjectorBounceMask(half3 surfNormal, float3 lightDir)
{
    float3 toWater = normalize(float3(lightDir.x, -max(abs(lightDir.y), 0.30f), lightDir.z));
    half sunBounce = saturate(dot(surfNormal, (half3)toWater));
    half upBounce = saturate(-surfNormal.y * 0.65h + (1.0h - abs(surfNormal.y)) * 0.55h);
    half aligned = max(sunBounce, upBounce * 0.85h);
    half nonFloorMask = 1.0h - smoothstep(0.35h, 0.72h, surfNormal.y);
    return smoothstep(_NormalCutoff, min(_NormalCutoff + 0.35h, 1.0h), aligned) * nonFloorMask;
}

inline half3 EvaluateProjectorShadowedLightTint(
    WoterShadowSample waterShadow,
    out float3 activeLightDir)
{
    half3 sunCol = _LightColor0.rgb;
    half sunLum = dot(sunCol, half3(0.2126h, 0.7152h, 0.0722h));
    bool hasSun = sunLum > 1e-4h && _WorldSpaceLightPos0.y > -0.05f;

    if (hasSun)
    {
        activeLightDir = normalize(_WorldSpaceLightPos0.xyz);
        half sunElev = smoothstep(-0.04h, 0.25h, (half)activeLightDir.y);
        half3 sunBounce = sunCol * (sunElev * _SunInfluence * waterShadow.sunVis);
        half3 ambientBounce = half3(0.68h, 0.90h, 1.00h)
                            * (_IndoorBounceStrength * lerp(0.18h, 1.0h, waterShadow.sunVis * waterShadow.skyVis)
                             + waterShadow.bakedLocalLight * 0.55h);
        return (sunBounce + ambientBounce) * _CausticColor.rgb;
    }

    activeLightDir = waterShadow.hasBakedSunDir ? waterShadow.bakedSunDir : float3(0.18f, 0.92f, 0.34f);
    half3 bakedSunBounce = half3(0.96h, 0.94h, 0.88h) * (_SunInfluence * waterShadow.sunVis * (waterShadow.hasBakedSunDir ? 0.85h : 0.0h));
    half3 indoorOnly = half3(0.68h, 0.90h, 1.00h)
                     * (_IndoorBounceStrength * lerp(0.20h, 1.0h, waterShadow.sunVis * waterShadow.skyVis)
                      + waterShadow.bakedLocalLight * 0.75h);
    return (bakedSunBounce + indoorOnly) * _CausticColor.rgb;
}

inline half3 SampleReflectedWallCausticsFast(
    float2 waterPlaneXz,
    float heightAboveWater,
    WoterCausticWaveFrame wf,
    half effectiveIntensity)
{
    float projTiling = _WaveTiling * 0.72f;
    float mipLod = saturate(heightAboveWater * 0.38f) * 2.1f;
    float2 uv1 = WoterWorldToWaveFrame(waterPlaneXz * projTiling, (float2)wf.dir12.xy);

    #if defined(_WOTER_ANIMATION_ON)
        bool hasWind = _EnableWind > 0.5h;
        float scale2 = hasWind ? 1.37f : 1.09f;
        half chopW = min(ComputeWoterViscousChopWeight(_Viscosity), 1.15h);
        uv1.x -= wf.phases12.x;

        half4 center1 = tex2Dlod(_DistortionLUT, float4(uv1, 0.0f, mipLod));
        half2 slope1 = DecodeWoterSlope(center1.rg, _LutMaxSlope);
        float2 uv2 = WoterWorldToWaveFrame(waterPlaneXz * (projTiling * scale2), (float2)wf.dir12.zw)
                   + float2(0.41f, 0.29f) - (float2)(slope1 * (0.050h * chopW));
        uv2.x -= wf.phases12.y;

        half c1 = DecodeWoterCaustic(center1.a, _LutMaxCaustic);
        half c2 = DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv2, 0.0f, mipLod)).a, _LutMaxCaustic);
        half twoOctave = 0.48h * (c1 + c2) + 0.30h * (c1 * c2);
        half blended = abs(_WaveSpeed) > 1e-4f ? lerp(c1, twoOctave, saturate(chopW)) : c1;
        half prismShift = (slope1.x - slope1.y) * (_ChromaticDispersion * 42.0h);
    #else
        half4 center1 = tex2Dlod(_DistortionLUT, float4(uv1, 0.0f, mipLod));
        half2 slope1 = DecodeWoterSlope(center1.rg, _LutMaxSlope);
        half blended = DecodeWoterCaustic(center1.a, _LutMaxCaustic);
        half prismShift = (slope1.x - slope1.y) * (_ChromaticDispersion * 42.0h);
    #endif

    half baseVal = saturate(max(blended - 0.52h, 0.0h) * 0.62h);
    half ribbon = baseVal * (0.82h + 0.18h * baseVal) + 0.04h * saturate(blended * 0.45h);
    half3 prismatic = max(half3(ribbon + prismShift, ribbon, ribbon - prismShift), 0.0h);
    half3 scaled = prismatic * effectiveIntensity;
    return scaled / (1.0h + scaled * 0.85h);
}

half4 WoterProjectorFrag(WoterProjectorV2f i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    float3 surfWorldPos;
    half3 surfNormal;
    half boxMask = 1.0h;

    #if defined(_PROJECTORMODE_SURFACEOVERLAY)
        surfWorldPos = i.worldPos;
        surfNormal = normalize(i.worldNormal);
    #else
        float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
        float sceneEyeZ = LinearEyeDepth(rawDepth);
        clip(_ProjectionParams.z * 0.98f - sceneEyeZ);

        float3 ray = i.viewRay * (sceneEyeZ / max(i.screenPos.w, 1e-4f));
        surfWorldPos = _WorldSpaceCameraPos + ray;

        float3 localPos = mul(unity_WorldToObject, float4(surfWorldPos, 1.0f)).xyz;
        float3 distToEdge = 0.5f - abs(localPos);
        clip(min(distToEdge.x, min(distToEdge.y, distToEdge.z)));

        float soft = max((float)_EdgeSoftness, 0.01f);
        half3 edgeFade = saturate((half3)(distToEdge / soft));
        boxMask = edgeFade.x * edgeFade.y * edgeFade.z;

        float3 rawN = normalize(cross(ddy(surfWorldPos), ddx(surfWorldPos)) + float3(1e-6f, 1e-6f, 1e-6f));
        surfNormal = (half3)(dot(rawN, ray) > 0.0f ? -rawN : rawN);

        // Suppress exterior wall faces & roof tops near the projector shell that face AWAY from the pool interior.
        float3 localN = normalize(mul((float3x3)unity_WorldToObject, (float3)surfNormal) + float3(1e-6f, 1e-6f, 1e-6f));
        float shellMax = max(abs(localPos.x), max(abs(localPos.z), max(localPos.y, 0.0f)));
        half shellFactor = (half)smoothstep(0.30f, 0.44f, shellMax);
        float3 radialOut = normalize(float3(localPos.x, max(localPos.y, 0.0f), localPos.z) + float3(1e-5f, 1e-5f, 1e-5f));
        half outwardFacing = (half)smoothstep(0.12f, 0.42f, dot(localN, radialOut));
        boxMask *= (1.0h - shellFactor * outwardFacing);
    #endif

    float heightAboveWater = surfWorldPos.y - _WaterSurfaceY;
    clip(heightAboveWater);

    bool hasRtSun = dot(_LightColor0.rgb, half3(0.2126h, 0.7152h, 0.0722h)) > 1e-4h && _WorldSpaceLightPos0.y > -0.05f;
    float3 prelimDir = hasRtSun ? normalize(_WorldSpaceLightPos0.xyz) : float3(0.25f, 0.85f, 0.45f);

    float reflY = max(abs(prelimDir.y), 0.35f);
    float verticalWallWeight = 1.0f - saturate(abs((float)surfNormal.y));
    float2 sunShift = prelimDir.xz * (heightAboveWater / reflY) * lerp(0.75f, 0.28f, verticalWallWeight);
    float2 wallOrtho = (float2)(-surfNormal.xz) * (heightAboveWater * 0.90f * verticalWallWeight);
    float2 waterPlaneXz = surfWorldPos.xz + sunShift + wallOrtho;

    WoterShadowSample waterShadow = EvaluateWoterShadows(
        float3(waterPlaneXz.x, _WaterSurfaceY, waterPlaneXz.y), 1.0h, _ShadowStrength);
    float3 activeLightDir;
    half3 lightTint = EvaluateProjectorShadowedLightTint(waterShadow, activeLightDir);

    half bounceMask = EvaluateProjectorBounceMask(surfNormal, activeLightDir);
    half waterlineFade = smoothstep(0.0h, 0.16h, (half)heightAboveWater);
    half heightDecay = (half)(1.0f / (1.0f + heightAboveWater * heightAboveWater * (float)_HeightAttenuation));
    half totalMask = boxMask * bounceMask * waterlineFade * heightDecay;
    if (totalMask <= 1e-4h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

    half effectiveIntensity = _CausticIntensity * ComputeWoterIorBounceGain(_WaterIOR) * clamp(_RippleStrength, 0.0h, 1.5h);
    half dynCausticMod = ApplyWoterDynamicCaustics(
        waterPlaneXz, _DynamicWaveStrength, (half)min(heightAboveWater * 0.30f, 0.75f), waterPlaneXz);
    WoterCausticWaveFrame wf = { i.waveDir12, i.phases12 };
    half3 caustics = SampleReflectedWallCausticsFast(waterPlaneXz, heightAboveWater, wf, effectiveIntensity);

    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        half dynBoost = max(dynCausticMod, -0.30h);
        caustics = max(caustics * (1.0h + dynBoost * 0.50h) + max(dynBoost, 0.0h) * (effectiveIntensity * 0.45h), 0.0h);
    #endif

    return half4(caustics * lightTint * totalMask, 0.0h);
}

#endif
