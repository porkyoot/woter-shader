#ifndef WOTER_CAUSTIC_FLOOR_PASSES_INCLUDED
#define WOTER_CAUSTIC_FLOOR_PASSES_INCLUDED

#include "WoterLighting.cginc"
#include "WoterWaveAnimation.cginc"
#include "WoterDynamicDisplacement.cginc"
#include "WoterShadows.cginc"

sampler2D _DistortionLUT;
half4 _BaseColor, _AltColor, _AbsorptionTint, _DeepFogColor;
float _CheckerScale, _WaterSurfaceY, _WaveTiling, _WaveSpeed, _BasinDepth, _WindAngleDeg, _AnimTimeOffset;
half _LutMaxSlope, _LutMaxCaustic, _RippleStrength, _WaterIOR, _Viscosity;
half _CausticIntensity, _ChromaticDispersion, _EnableWind, _DynamicWaveStrength;

inline half3 SampleFloorAlbedoAndAbsorption(float3 worldPos, out float submergence)
{
    float2 tileCoord = floor(worldPos.xz * _CheckerScale);
    float checker = fmod(abs(tileCoord.x + tileCoord.y), 2.0f);
    half3 albedo = lerp(_AltColor.rgb, _BaseColor.rgb, (half)checker);
    submergence = max(0.0f, _WaterSurfaceY - worldPos.y);
    half3 absorbed = lerp(half3(1.0h, 1.0h, 1.0h), _AbsorptionTint.rgb, saturate((half)(submergence * 0.36f)));
    return albedo * absorbed;
}

inline half3 SampleProjectedCaustics(
    float3 worldPos,
    half3 worldNormal,
    float3 lightDir,
    float submergence,
    WoterCausticWaveFrame waveFrame)
{
    float eta = 1.0f / max((float)_WaterIOR, 1.0001f);
    float2 refractedXz = lightDir.xz * eta;
    float sin2ThetaT = dot(refractedXz, refractedXz);
    float refractedY = sqrt(max(1.0f - sin2ThetaT, 0.06f));

    float2 sunHorizontal = normalize(lightDir.xz + float2(1e-4f, 1e-4f));
    float2 rayProjXz = worldPos.xz + (refractedXz / refractedY) * submergence;
    WoterShadowSample entryShadow = EvaluateWoterShadows(
        float3(rayProjXz.x, _WaterSurfaceY, rayProjXz.y), 1.0h, _ShadowStrength);
    half iorGain = ComputeWoterIorCausticGain(_WaterIOR);
    half effectiveIntensity = _CausticIntensity * iorGain * clamp(_RippleStrength, 0.0h, 1.5h)
                            * (entryShadow.sunVis * entryShadow.sunVis);

    half dynCausticMod = ApplyWoterDynamicCaustics(
        rayProjXz, _DynamicWaveStrength, (half)min(submergence * 0.42f, 0.85f), rayProjXz);

    half effSpeed = (half)ComputeWoterViscousWaveSpeed(_WaveSpeed, (float)_Viscosity);
    half3 caustic = SampleAnimatedFloorCausticsFast(
        _DistortionLUT, rayProjXz, _WaveTiling, waveFrame, (float)effSpeed,
        _EnableWind, sunHorizontal, _LutMaxSlope, _LutMaxCaustic, effectiveIntensity, _ChromaticDispersion, _Viscosity);

    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        half dynFocus = max(dynCausticMod, -0.35h);
        caustic = max(caustic * (1.0h + dynFocus * 0.55h) + max(dynFocus, 0.0h) * (effectiveIntensity * 0.65h), 0.0h);
    #endif

    half subMask = saturate((half)(submergence * 4.0f)) * saturate(worldNormal.y * 0.72h + 0.28h)
                 * saturate((half)(lightDir.y * 3.0f));
    return caustic * subMask;
}

struct CausticBaseAppdata
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 uv1 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct CausticBaseV2f
{
    float4 pos : SV_POSITION;
    float3 worldPos : TEXCOORD0;
    half3 worldNormal : TEXCOORD1;
    float4 lmAndPhases : TEXCOORD2;
    half4 waveDir12 : TEXCOORD3;
    UNITY_SHADOW_COORDS(4)
    UNITY_VERTEX_OUTPUT_STEREO
};

CausticBaseV2f CausticVertBase(CausticBaseAppdata v)
{
    CausticBaseV2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(CausticBaseV2f, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.pos = UnityObjectToClipPos(v.vertex);
    o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);
    #if defined(LIGHTMAP_ON)
        o.lmAndPhases.xy = v.uv1 * unity_LightmapST.xy + unity_LightmapST.zw;
    #endif
    float scale2 = _EnableWind > 0.5h ? 1.41f : 1.08f;
    float effSpeed = ComputeWoterViscousWaveSpeed(_WaveSpeed, (float)_Viscosity);
    WoterCausticWaveFrame wf = ComputeCausticWaveFrame(
        _WaveTiling, scale2, _Time.y + _AnimTimeOffset, effSpeed, _BasinDepth, _WindAngleDeg, _EnableWind);
    o.waveDir12 = wf.dir12;
    o.lmAndPhases.zw = wf.phases12;
    UNITY_TRANSFER_SHADOW(o, v.uv1);
    return o;
}

half4 CausticFragBase(CausticBaseV2f i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    half3 n = normalize(i.worldNormal);
    float submergence;
    half3 tintedAlbedo = SampleFloorAlbedoAndAbsorption(i.worldPos, submergence);

    half3 bakedGi;
    half3 bakedDomDir;
    EvaluateWoterBakedGi(i.lmAndPhases.xy, n, bakedGi, bakedDomDir);

    UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
    half receiverShadow = lerp(1.0h, (half)atten, _ShadowStrength);
    half3 directColor = _LightColor0.rgb * receiverShadow;
    float3 primaryDir = normalize(_WorldSpaceLightPos0.xyz);
    bool hasRealtimeSun = dot(_LightColor0.rgb, half3(0.2126h, 0.7152h, 0.0722h)) > 1e-4h;

    half sunElevationFactor = hasRealtimeSun
        ? lerp(0.08h, 1.0h, smoothstep(-0.14h, 0.38h, (half)primaryDir.y))
        : 1.0h;
    half sunSkyBounce = saturate((half)primaryDir.y * 0.8h + 0.2h) * dot(directColor, half3(0.2126h, 0.7152h, 0.0722h));
    half3 skyHemisphere = lerp(half3(0.10h, 0.14h, 0.18h), half3(0.20h, 0.28h, 0.38h), n.y * 0.5h + 0.5h) * sunSkyBounce;
    bakedGi = max(bakedGi * sunElevationFactor, skyHemisphere);

    WoterShadowSample floorBaked = EvaluateWoterShadows(i.worldPos, receiverShadow, _ShadowStrength);
    bakedGi += floorBaked.bakedLocalLight * half3(0.95h, 0.90h, 0.82h);
    half bakedLmContrast = smoothstep(0.08h, 0.42h, dot(bakedGi, half3(0.2126h, 0.7152h, 0.0722h)));

    float3 causticDir = hasRealtimeSun ? primaryDir : (floorBaked.hasBakedSunDir ? floorBaked.bakedSunDir : (float3)bakedDomDir);
    half3 causticLightCol = hasRealtimeSun
        ? (_LightColor0.rgb * (receiverShadow * receiverShadow))
        : (bakedGi * (bakedLmContrast * floorBaked.sunVis));
    WoterCausticWaveFrame wf = { i.waveDir12, i.lmAndPhases.zw };
    half3 caustics = SampleProjectedCaustics(i.worldPos, n, causticDir, submergence, wf) * causticLightCol;

    half ndotl = saturate(dot(n, (half3)primaryDir));
    half3 litRgb = tintedAlbedo * (bakedGi + directColor * ndotl + caustics);

    if (_WorldSpaceCameraPos.y < _WaterSurfaceY)
    {
        float dist = length(_WorldSpaceCameraPos - i.worldPos);
        half fog = saturate(1.0h - (half)exp(-dist * 0.045f));
        half3 litFog = _DeepFogColor.rgb * clamp(bakedGi + directColor * 0.5h, 0.05h, 1.2h);
        litRgb = lerp(litRgb, litFog, fog);
    }

    return half4(litRgb, 1.0h);
}

struct CausticAddAppdata
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct CausticAddV2f
{
    float4 pos : SV_POSITION;
    float3 worldPos : TEXCOORD0;
    half3 worldNormal : TEXCOORD1;
    half4 waveDir12 : TEXCOORD2;
    float2 phases12 : TEXCOORD3;
    UNITY_LIGHTING_COORDS(4, 5)
    UNITY_VERTEX_OUTPUT_STEREO
};

CausticAddV2f CausticVertAdd(CausticAddAppdata v)
{
    CausticAddV2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(CausticAddV2f, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.pos = UnityObjectToClipPos(v.vertex);
    o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);
    float scale2 = _EnableWind > 0.5h ? 1.41f : 1.08f;
    float effSpeed = ComputeWoterViscousWaveSpeed(_WaveSpeed, (float)_Viscosity);
    WoterCausticWaveFrame wf = ComputeCausticWaveFrame(
        _WaveTiling, scale2, _Time.y + _AnimTimeOffset, effSpeed, _BasinDepth, _WindAngleDeg, _EnableWind);
    o.waveDir12 = wf.dir12;
    o.phases12 = wf.phases12;
    UNITY_TRANSFER_LIGHTING(o, float2(0.0f, 0.0f));
    return o;
}

half4 CausticFragAdd(CausticAddV2f i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
    half3 lightCol = _LightColor0.rgb * (half)atten;
    if (dot(lightCol, half3(0.2126h, 0.7152h, 0.0722h)) <= 1e-5h)
    {
        return half4(0.0h, 0.0h, 0.0h, 0.0h);
    }

    half3 n = normalize(i.worldNormal);
    float submergence;
    half3 tintedAlbedo = SampleFloorAlbedoAndAbsorption(i.worldPos, submergence);

    float3 lightDir = normalize(_WorldSpaceLightPos0.xyz - i.worldPos * _WorldSpaceLightPos0.w);
    half ndotl = saturate(dot(n, (half3)lightDir) * 0.80h + 0.20h);
    WoterCausticWaveFrame wf = { i.waveDir12, i.phases12 };
    half3 caustics = SampleProjectedCaustics(i.worldPos, n, lightDir, submergence, wf);

    half3 addRgb = tintedAlbedo * (ndotl + caustics) * lightCol;
    if (_WorldSpaceCameraPos.y < _WaterSurfaceY)
    {
        float dist = length(_WorldSpaceCameraPos - i.worldPos);
        addRgb *= (half)exp(-dist * 0.045f);
    }

    return half4(addRgb, 1.0h);
}

#endif
