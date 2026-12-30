#ifndef WOTER_CAUSTIC_PROJECTOR_PASSES_INCLUDED
#define WOTER_CAUSTIC_PROJECTOR_PASSES_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "WoterWaveAnimation.cginc"
#include "WoterDynamicDisplacement.cginc"

// =============================================================================
// WoterShoder Indoor Pool Wall & Ceiling Caustic Pattern Projector
// Projects silky, height-defocused upward-reflected catacaustics from WoterDistortionLUT.png:
//   - DepthVolume mode (1 draw call for entire indoor pool room, VR SPS-I stereo safe)
//   - SurfaceOverlay mode (0 depth texture reads for ultra-low-spec Quest worlds)
// =============================================================================

UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

sampler2D _DistortionLUT;
half4 _CausticColor;
half _CausticIntensity, _ChromaticDispersion, _HeightAttenuation, _EdgeSoftness;
half _NormalCutoff, _IndoorBounceStrength, _SunInfluence;
half _LutMaxSlope, _LutMaxCaustic, _RippleStrength, _EnableWind, _DynamicWaveStrength;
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

inline half3 EvaluateProjectorLightTint(out float3 activeLightDir)
{
    half3 sunCol = _LightColor0.rgb;
    half sunLum = dot(sunCol, half3(0.2126h, 0.7152h, 0.0722h));
    bool hasSun = sunLum > 1e-4h && _WorldSpaceLightPos0.y > -0.05f;

    activeLightDir = hasSun ? normalize(_WorldSpaceLightPos0.xyz) : float3(0.18f, 0.92f, 0.34f);
    half sunElev = hasSun ? smoothstep(-0.04h, 0.25h, (half)activeLightDir.y) : 0.0h;

    half3 sunContribution = sunCol * (sunElev * _SunInfluence);
    half3 indoorBounce = half3(0.68h, 0.90h, 1.00h) * _IndoorBounceStrength;
    return (sunContribution + indoorBounce) * _CausticColor.rgb;
}

// Physical height-defocused reflected catacaustics: sharp near waterline (mip 0), silky on high ceilings (mip 2).
inline half3 SampleReflectedWallCaustics(
    float2 waterPlaneXz,
    float heightAboveWater,
    float2 sunHoriz,
    half effectiveIntensity)
{
    float projTiling = _WaveTiling * 0.72f;
    float timeSec = _Time.y + _AnimTimeOffset;
    float mipLod = saturate(heightAboveWater * 0.38f) * 2.1f;
    float2 disp = sunHoriz * ((float)_ChromaticDispersion * (1.0f + heightAboveWater * 0.20f));
    bool hasWind = _EnableWind > 0.5h;

    #if defined(_WOTER_ANIMATION_ON)
        float2 d1, d2, d3;
        ComputeWoterOctaveDirectors(_WindAngleDeg, _EnableWind, d1, d2, d3);
        if (!hasWind) d2 = float2(-0.8660254f, 0.5f);

        float scale2 = hasWind ? 1.37f : 1.09f;
        float r1 = WoterDispersiveUvRate(projTiling, _BasinDepth, _WaveSpeed);
        float r2 = WoterDispersiveUvRate(projTiling * scale2, _BasinDepth, _WaveSpeed);

        float2 uv1 = WoterWorldToWaveFrame(waterPlaneXz * projTiling, d1);
        uv1.x -= frac(r1 * timeSec);

        half4 center1 = tex2Dlod(_DistortionLUT, float4(uv1, 0.0f, mipLod));
        float2 snellWarp = (float2)(DecodeWoterSlope(center1.rg, _LutMaxSlope) * 0.050h);

        float2 uv2 = WoterWorldToWaveFrame(waterPlaneXz * (projTiling * scale2), d2) + float2(0.41f, 0.29f) - snellWarp;
        uv2.x -= frac(r2 * timeSec);

        half3 c1 = half3(
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv1 + disp, 0.0f, mipLod)).a, _LutMaxCaustic),
            DecodeWoterCaustic(center1.a, _LutMaxCaustic),
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv1 - disp, 0.0f, mipLod)).a, _LutMaxCaustic));

        half3 c2 = half3(
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv2 + disp, 0.0f, mipLod)).a, _LutMaxCaustic),
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv2, 0.0f, mipLod)).a, _LutMaxCaustic),
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv2 - disp, 0.0f, mipLod)).a, _LutMaxCaustic));

        half3 blended = abs(_WaveSpeed) > 1e-4f
            ? (0.45h * (c1 + c2) + 0.55h * sqrt(max(c1 * c2, 0.0h)) * 1.15h)
            : c1;
    #else
        float rad = hasWind ? (_WindAngleDeg * (WOTER_ANIM_PI / 180.0f)) : 0.0f;
        float2 d1 = float2(cos(rad), sin(rad));
        float2 uv1 = WoterWorldToWaveFrame(waterPlaneXz * projTiling, d1);
        half3 blended = half3(
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv1 + disp, 0.0f, mipLod)).a, _LutMaxCaustic),
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv1, 0.0f, mipLod)).a, _LutMaxCaustic),
            DecodeWoterCaustic(tex2Dlod(_DistortionLUT, float4(uv1 - disp, 0.0f, mipLod)).a, _LutMaxCaustic));
    #endif

    // Silky reflected-bounce curve: keeps bright focal ribbons crisp without harsh black holes.
    half3 ribbons = pow(saturate(max(blended - 0.52h, 0.0h) * 0.62h), 1.25h) + 0.04h * saturate(blended * 0.45h);
    half3 scaled = ribbons * effectiveIntensity;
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
    #endif

    float heightAboveWater = surfWorldPos.y - _WaterSurfaceY;
    clip(heightAboveWater);

    float3 activeLightDir;
    half3 lightTint = EvaluateProjectorLightTint(activeLightDir);

    half bounceMask = EvaluateProjectorBounceMask(surfNormal, activeLightDir);
    half waterlineFade = smoothstep(0.0h, 0.16h, (half)heightAboveWater);
    half heightDecay = (half)(1.0f / (1.0f + heightAboveWater * heightAboveWater * (float)_HeightAttenuation));
    half totalMask = boxMask * bounceMask * waterlineFade * heightDecay;
    if (totalMask <= 1e-4h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

    // Orthogonal wall-normal projection prevents diagonal stretching on side walls under oblique sun angles.
    float reflY = max(abs(activeLightDir.y), 0.35f);
    float verticalWallWeight = 1.0f - saturate(abs((float)surfNormal.y));
    float2 sunShift = activeLightDir.xz * (heightAboveWater / reflY) * lerp(0.75f, 0.28f, verticalWallWeight);
    float2 wallOrtho = (float2)(-surfNormal.xz) * (heightAboveWater * 0.90f * verticalWallWeight);
    float2 waterPlaneXz = surfWorldPos.xz + sunShift + wallOrtho;

    float2 sunHoriz = normalize(activeLightDir.xz + float2(1e-4f, 1e-4f));
    half effectiveIntensity = _CausticIntensity * clamp(_RippleStrength, 0.0h, 1.5h);
    half dynCausticMod = ApplyWoterDynamicCaustics(
        waterPlaneXz, _DynamicWaveStrength, (half)min(heightAboveWater * 0.30f, 0.75f), waterPlaneXz);
    half3 caustics = SampleReflectedWallCaustics(waterPlaneXz, heightAboveWater, sunHoriz, effectiveIntensity);

    #if defined(_WOTER_DYNAMIC_DISPLACEMENT_ON)
        half dynBoost = max(dynCausticMod, -0.30h);
        caustics = max(caustics * (1.0h + dynBoost * 0.50h) + max(dynBoost, 0.0h) * (effectiveIntensity * 0.45h), 0.0h);
    #endif

    return half4(caustics * lightTint * totalMask, 0.0h);
}

#endif
