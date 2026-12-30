#ifndef WOTER_SURFACE_PASSES_INCLUDED
#define WOTER_SURFACE_PASSES_INCLUDED

#include "WoterLighting.cginc"
#include "WoterReflections.cginc"
#include "WoterWaveAnimation.cginc"
#include "WoterDynamicDisplacement.cginc"
#include "WoterShadows.cginc"

sampler2D _DistortionLUT;
half4 _DownColor, _OutColor, _HorizonSkyColor, _ZenithSkyColor, _CrestScatterColor;
half _OpticalDepth, _MinAmbientFloor, _EnableBoxProjection, _ReflectionIntensity, _MirrorDistortion, _EnableWind;
half _LutMaxSlope, _RippleStrength, _CrestScatterStrength, _WaterIOR, _Viscosity, _SunGlintIntensity, _SunRoughness, _OrbitalWarp;
half _DynamicWaveStrength, _DynamicVertexHeight;
float _WaveTiling, _WaveSpeed, _BasinDepth, _WindAngleDeg, _AnimTimeOffset;

struct WoterBaseAppdata
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 uv1 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct WoterBaseV2f
{
    float4 pos : SV_POSITION;
    float4 animUv12 : TEXCOORD0;
    half4 waveDir12 : TEXCOORD1;
    half3 worldNormal : TEXCOORD2;
    float3 worldPos : TEXCOORD3;
    float2 lightmapUv : TEXCOORD4;
    UNITY_SHADOW_COORDS(5)
    #if defined(_REFLECTIONMODE_FULLMIRROR)
        float4 mirrorProj : TEXCOORD6;
    #endif
    UNITY_VERTEX_OUTPUT_STEREO
};

WoterBaseV2f WoterVertBase(WoterBaseAppdata v)
{
    WoterBaseV2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(WoterBaseV2f, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.worldPos.y += SampleWoterDynamicVertexHeight(o.worldPos.xz, _DynamicVertexHeight);
    o.pos = mul(UNITY_MATRIX_VP, float4(o.worldPos, 1.0f));
    o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);

    float timeSec = _Time.y + _AnimTimeOffset;
    float effSpeed = ComputeWoterViscousWaveSpeed(_WaveSpeed, (float)_Viscosity);
    WoterAnimatedUvs uvs = ComputeAnimatedSurfaceUvs(
        o.worldPos.xz, _WaveTiling, timeSec, effSpeed, _BasinDepth, _WindAngleDeg, _EnableWind);
    o.animUv12 = uvs.uv12;
    o.waveDir12 = uvs.dir12;

    #if defined(LIGHTMAP_ON)
        o.lightmapUv = v.uv1 * unity_LightmapST.xy + unity_LightmapST.zw;
    #endif
    #if defined(_REFLECTIONMODE_FULLMIRROR)
        o.mirrorProj = ComputeNonStereoScreenPos(o.pos);
    #endif
    UNITY_TRANSFER_SHADOW(o, v.uv1);
    return o;
}

half4 WoterFragBase(WoterBaseV2f i, fixed facing : VFACE) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    WoterAnimatedUvs uvs = { i.animUv12, i.waveDir12 };
    half2 combinedSlope;
    half waveHeight;
    SampleAnimatedSurfaceLut(_DistortionLUT, uvs, _EnableWind, _LutMaxSlope, _OrbitalWarp, _Viscosity, combinedSlope, waveHeight);
    ApplyWoterDynamicSurface(i.worldPos.xz, _DynamicWaveStrength, combinedSlope, waveHeight);

    bool frontFace = facing >= 0.0;
    half3 geomN = normalize(i.worldNormal) * (frontFace ? 1.0h : -1.0h);
    half3 n = ReconstructWoterWorldNormal(geomN, combinedSlope, _RippleStrength);
    half3 v = (half3)normalize(_WorldSpaceCameraPos - i.worldPos);
    half geomCosI = max(saturate(dot(geomN, v)), 0.06h);
    half effRough = ComputeWoterViscousRoughness(_SunRoughness, _Viscosity);

    half3 bakedGi;
    half3 bakedDomDir;
    EvaluateWoterBakedGi(i.lightmapUv, n, bakedGi, bakedDomDir);
    bakedGi = max(bakedGi, half3(_MinAmbientFloor, _MinAmbientFloor, _MinAmbientFloor));

    UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
    float3 primaryLightDir = normalize(_WorldSpaceLightPos0.xyz);
    bool hasRealtimeSun = dot(_LightColor0.rgb, half3(0.2126h, 0.7152h, 0.0722h)) > 1e-4h;

    half crestBase = smoothstep(0.45h, 0.92h, waveHeight) * (_CrestScatterStrength * 0.55h);
    half3 downAlbedo = lerp(_DownColor.rgb, _CrestScatterColor.rgb, crestBase);
    half sunElevationFactor = hasRealtimeSun
        ? lerp(0.10h, 1.0h, smoothstep(-0.14h, 0.38h, (half)primaryLightDir.y))
        : 1.0h;

    float3 activeDir;
    half3 activeLightCol;
    half reflShadowFactor = ResolveWoterSurfaceShadowLighting(
        i.worldPos, (half)atten, hasRealtimeSun, primaryLightDir, _LightColor0.rgb,
        bakedGi, bakedDomDir, activeDir, activeLightCol);
    half activeGlint = hasRealtimeSun ? _SunGlintIntensity : (_SunGlintIntensity * 0.55h);

    if (!frontFace)
    {
        half fresnel = EvaluateUnderwaterSnellFresnel(n, v, _WaterIOR);
        WoterSurfaceInput underSurf = { i.worldPos, uvs.uv12.xy, geomN, n, v, waveHeight, fresnel, false };
        half3 underTirAlbedo = lerp(_DownColor.rgb * 0.42h, _OutColor.rgb * 0.52h, crestBase + 0.28h);
        half3 ambientUnder = lerp(downAlbedo, underTirAlbedo, fresnel)
                           * (bakedGi * (hasRealtimeSun ? (0.20h + 0.35h * sunElevationFactor) : 0.65h));
        half4 directUnder = EvaluateWoterUnderwaterLight(
            underSurf, activeDir, activeLightCol, downAlbedo * 0.70h, underTirAlbedo * 0.70h,
            rcp(_WaterIOR), activeGlint, effRough);
        return half4(ambientUnder + directUnder.rgb, saturate(lerp(_DownColor.a, 0.985h, fresnel) + directUnder.a));
    }

    half cosThetaI = max(saturate(dot(n, v)), geomCosI * 0.42h);
    half fresnel = EvaluateAirToWaterFresnelFast(cosThetaI, rcp(_WaterIOR));
    half volumeOpacity = saturate(1.0h - exp2(-1.442695h * (_OpticalDepth / geomCosI)));
    half3 waterAlbedo = lerp(downAlbedo, _OutColor.rgb, volumeOpacity);

    WoterSurfaceInput surf = { i.worldPos, uvs.uv12.xy, geomN, n, v, waveHeight, fresnel, true };
    half3 glintAndMieOnly;
    half4 bodyDirect = EvaluateWoterDirectLightSplit(
        surf, activeDir, activeLightCol, waterAlbedo,
        _CrestScatterColor.rgb, _CrestScatterStrength, activeGlint, effRough, glintAndMieOnly);

    half3 effectiveGi = bakedGi * (hasRealtimeSun ? (0.35h + 0.60h * sunElevationFactor) : 0.75h);
    half3 litWaterBody = waterAlbedo * effectiveGi + bodyDirect.rgb;
    float4 mirrorProj = float4(0.0f, 0.0f, 0.0f, 1.0f);
    #if defined(_REFLECTIONMODE_FULLMIRROR)
        mirrorProj = i.mirrorProj;
    #endif
    half3 envSkyRgb = EvaluateWoterReflection(
        i.worldPos, reflect(-v, n), mirrorProj, combinedSlope * _RippleStrength, effRough,
        _EnableBoxProjection, _MirrorDistortion, _ReflectionIntensity, sunElevationFactor,
        _HorizonSkyColor.rgb, _ZenithSkyColor.rgb) * reflShadowFactor;

    half totalTransmittance = (1.0h - fresnel) * (1.0h - max(volumeOpacity, _DownColor.a));
    half alpha = saturate(1.0h - totalTransmittance * (1.0h - _OutColor.a * 0.12h));
    half reflWeight = saturate(fresnel / max(alpha, 0.08h)) * 0.85h;
    return half4(lerp(litWaterBody, envSkyRgb, reflWeight) + glintAndMieOnly, saturate(alpha + bodyDirect.a));
}

struct WoterAddAppdata
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct WoterAddV2f
{
    float4 pos : SV_POSITION;
    float4 animUv12 : TEXCOORD0;
    half4 waveDir12 : TEXCOORD1;
    half3 worldNormal : TEXCOORD2;
    float3 worldPos : TEXCOORD3;
    UNITY_LIGHTING_COORDS(4, 5)
    UNITY_VERTEX_OUTPUT_STEREO
};

WoterAddV2f WoterVertAdd(WoterAddAppdata v)
{
    WoterAddV2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(WoterAddV2f, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.worldPos.y += SampleWoterDynamicVertexHeight(o.worldPos.xz, _DynamicVertexHeight);
    o.pos = mul(UNITY_MATRIX_VP, float4(o.worldPos, 1.0f));
    o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);

    float timeSec = _Time.y + _AnimTimeOffset;
    float effSpeed = ComputeWoterViscousWaveSpeed(_WaveSpeed, (float)_Viscosity);
    WoterAnimatedUvs uvs = ComputeAnimatedSurfaceUvs(
        o.worldPos.xz, _WaveTiling, timeSec, effSpeed, _BasinDepth, _WindAngleDeg, _EnableWind);
    o.animUv12 = uvs.uv12;
    o.waveDir12 = uvs.dir12;
    UNITY_TRANSFER_LIGHTING(o, float2(0.0f, 0.0f));
    return o;
}

half4 WoterFragAdd(WoterAddV2f i, fixed facing : VFACE) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
    half3 lightColor = _LightColor0.rgb * (half)atten;
    if (dot(lightColor, half3(0.2126h, 0.7152h, 0.0722h)) <= 1e-5h)
    {
        return half4(0.0h, 0.0h, 0.0h, 0.0h);
    }

    WoterAnimatedUvs uvs = { i.animUv12, i.waveDir12 };
    half2 combinedSlope;
    half waveHeight;
    SampleAnimatedSurfaceLut(_DistortionLUT, uvs, _EnableWind, _LutMaxSlope, _OrbitalWarp, _Viscosity, combinedSlope, waveHeight);
    ApplyWoterDynamicSurface(i.worldPos.xz, _DynamicWaveStrength, combinedSlope, waveHeight);

    bool frontFace = facing >= 0.0;
    half3 geomN = normalize(i.worldNormal) * (frontFace ? 1.0h : -1.0h);
    half3 n = ReconstructWoterWorldNormal(geomN, combinedSlope, _RippleStrength);
    half3 v = (half3)normalize(_WorldSpaceCameraPos - i.worldPos);
    half geomCosI = max(saturate(dot(geomN, v)), 0.06h);
    half effRough = ComputeWoterViscousRoughness(_SunRoughness, _Viscosity);
    float3 lightDir = normalize(_WorldSpaceLightPos0.xyz - i.worldPos * _WorldSpaceLightPos0.w);

    if (!frontFace)
    {
        half underFresnel = EvaluateUnderwaterSnellFresnel(n, v, _WaterIOR);
        half underAlpha = lerp(_DownColor.a, 0.985h, underFresnel);
        half crestBase = smoothstep(0.45h, 0.92h, waveHeight) * (_CrestScatterStrength * 0.55h);
        half3 downAlbedo = lerp(_DownColor.rgb, _CrestScatterColor.rgb, crestBase);
        half3 underTirAlbedo = lerp(_DownColor.rgb * 0.42h, _OutColor.rgb * 0.52h, crestBase + 0.28h);

        WoterSurfaceInput underSurf = { i.worldPos, uvs.uv12.xy, geomN, n, v, waveHeight, underFresnel, false };
        half4 underAdd = EvaluateWoterUnderwaterLight(
            underSurf, lightDir, lightColor, downAlbedo * underAlpha * 0.70h, underTirAlbedo * underAlpha * 0.70h,
            rcp(_WaterIOR), _SunGlintIntensity, effRough);
        return half4(underAdd.rgb, 0.0h);
    }

    half cosThetaI = max(saturate(dot(n, v)), geomCosI * 0.42h);
    half fresnel = EvaluateAirToWaterFresnelFast(cosThetaI, rcp(_WaterIOR));
    half volumeOpacity = saturate(1.0h - exp2(-1.442695h * (_OpticalDepth / geomCosI)));
    half baseAlpha = saturate(1.0h - (1.0h - fresnel) * (1.0h - max(volumeOpacity, _DownColor.a)));

    WoterSurfaceInput surf = { i.worldPos, uvs.uv12.xy, geomN, n, v, waveHeight, fresnel, true };
    half3 waterAlbedo = lerp(_DownColor.rgb, _OutColor.rgb, volumeOpacity);
    half3 addGlint;
    half4 addBody = EvaluateWoterDirectLightSplit(
        surf, lightDir, lightColor, waterAlbedo * baseAlpha,
        _CrestScatterColor.rgb * baseAlpha, _CrestScatterStrength, _SunGlintIntensity, effRough, addGlint);
    return half4(addBody.rgb + addGlint, 0.0h);
}

#endif
