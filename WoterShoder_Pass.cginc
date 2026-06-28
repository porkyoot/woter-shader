// WoterShoder_Pass.cginc — Shared vertex/fragment pass (included by PC and Quest shaders)

#ifndef WOTER_SHODER_PASS_INCLUDED
#define WOTER_SHODER_PASS_INCLUDED

#include "WoterShoder.cginc"
#include "AutoLight.cginc"

struct appdata
{
    float4 vertex : POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct v2f
{
    float4 pos      : SV_POSITION;
    half3  normal   : TEXCOORD0;
    float3 worldPos : TEXCOORD1;
    #ifdef _USE_REFRACTION
    float4 screenPos : TEXCOORD2;
    UNITY_FOG_COORDS(3)
    #else
    UNITY_FOG_COORDS(2)
    #endif
    UNITY_VERTEX_OUTPUT_STEREO
};

v2f vert(appdata v)
{
    v2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
    float2 wd = normalize(_WindDir.xy);

    SumWaves(wp, wd, _WindStrength, _Viscosity, o.worldPos, o.normal);

    o.pos = mul(UNITY_MATRIX_VP, float4(o.worldPos, 1.0));
    #ifdef _USE_REFRACTION
    o.screenPos = ComputeGrabScreenPos(o.pos);
    #endif
    UNITY_TRANSFER_FOG(o, o.pos);
    return o;
}

fixed4 frag(v2f i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    float3 n = i.normal;
    #ifdef _USE_RIPPLES
    n.xz -= CalculateRippleNoiseGradient(i.worldPos.xz, _Time.y * _RippleSpeed, i.worldPos);
    #endif
    n = normalize(n);

    float3 v    = normalize(_WorldSpaceCameraPos - i.worldPos);
    float3 l    = normalize(_WorldSpaceLightPos0.xyz);
    float  NdotV = saturate(dot(n, v));

    // ── Base color ─────────────────────────────────────────────
    #ifdef _USE_REFRACTION
    float2 screenUV   = i.screenPos.xy / i.screenPos.w;
    float2 refrOffset = n.xz * (1.0 - 1.0 / _IOR) * _RefractionScale;
    half3  waterCol   = tex2D(_WoterGrabTex, screenUV + refrOffset).rgb * _WaterColor.rgb;
    half   alpha      = 1.0;
    #else
    half3  waterCol = _WaterColor.rgb;
    half   alpha    = _WaterColor.a;
    waterCol *= CalculateWaterLighting(n, l, _LightColor0.rgb);
    #endif

    // ── Reflections ────────────────────────────────────────────
    #ifdef _USE_REFLECTIONS
    #ifdef WOTER_CHEAP_FRESNEL
    half fresnel = CalculateFresnelCheap(NdotV, _FresnelBias, _FresnelScale);
    #else
    half fresnel = CalculateFresnel(NdotV, _FresnelBias, _FresnelScale, _FresnelPow);
    #endif
    half3 envCol = SampleReflectionProbe(reflect(-v, n));
    waterCol = lerp(waterCol, envCol, fresnel * _ReflStrength);
    alpha    = max(alpha, fresnel * _ReflStrength);
    #endif

    // Refraction path is always opaque; transparent path respects _Opacity
    #ifdef _USE_REFRACTION
    fixed4 c = fixed4(waterCol, 1.0);
    #else
    fixed4 c = fixed4(waterCol, alpha * _Opacity);
    #endif
    UNITY_APPLY_FOG(i.fogCoord, c);
    return c;
}

#endif // WOTER_SHODER_PASS_INCLUDED
