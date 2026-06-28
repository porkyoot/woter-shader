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
    float3 normal   : TEXCOORD0;
    float3 worldPos : TEXCOORD1;
    UNITY_FOG_COORDS(2)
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

    float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
    float3 l = normalize(_WorldSpaceLightPos0.xyz);

    float3 waterCol = _WaterColor.rgb;
    float  alpha    = _WaterColor.a;

    waterCol *= CalculateWaterLighting(n, l, _LightColor0.rgb);

    #ifdef _USE_REFLECTIONS
    #ifdef WOTER_CHEAP_FRESNEL
    float fresnel = CalculateFresnelCheap(n, v);
    #else
    float fresnel = CalculateFresnel(n, v, _FresnelPow);
    #endif
    float3 refl   = reflect(-v, n);
    float3 envCol = SampleReflectionProbe(refl);
    waterCol = lerp(waterCol, envCol, fresnel * _ReflStrength);
    alpha    = max(alpha, fresnel * _ReflStrength);
    #endif

    fixed4 c = fixed4(waterCol, alpha * _Opacity);
    UNITY_APPLY_FOG(i.fogCoord, c);
    return c;
}

#endif // WOTER_SHODER_PASS_INCLUDED
