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
    #if defined(_USE_REFRACTION) || defined(_USE_DEPTH) || defined(_USE_FOAM)
    float4 screenPos : TEXCOORD2;
    UNITY_FOG_COORDS(3)
    #else
    UNITY_FOG_COORDS(2)
    #endif
    #ifdef _USE_FOAM
    float foamFactor : TEXCOORD4;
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
    #if defined(_USE_REFRACTION) || defined(_USE_DEPTH) || defined(_USE_FOAM)
    o.screenPos = ComputeGrabScreenPos(o.pos);
    #endif
    #ifdef _USE_FOAM
    // Vertical displacement above rest position drives crest foam
    o.foamFactor = saturate((o.worldPos.y - wp.y - _FoamCrestThreshold) / max(_FoamCrestRange, 0.001));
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

    float3 v     = normalize(_WorldSpaceCameraPos - i.worldPos);
    float3 l     = normalize(_WorldSpaceLightPos0.xyz);
    float  NdotV = saturate(dot(n, v));

    // ── Shared depth sample (reused by depth color + foam) ─────
    #if defined(_USE_DEPTH) || defined(_USE_FOAM)
    float sceneDepthEye = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos)));
    float waterDepth    = sceneDepthEye - i.screenPos.w;
    #endif

    // ── Depth color ────────────────────────────────────────────
    #ifdef _USE_DEPTH
    float depthFade     = saturate(waterDepth / max(_DepthRange, 0.001));
    // When depth texture is unavailable (waterDepth < 0), skip edge fade rather than going transparent
    half  edgeFadeFactor = waterDepth < 0.0 ? 1.0h : saturate((half)(waterDepth / max(_DepthEdgeFade, 0.001)));
    half3 baseColor = lerp(_WaterColor.rgb, _DeepColor.rgb, depthFade);
    half  baseAlpha = lerp(_WaterColor.a,   _DeepColor.a,   depthFade) * edgeFadeFactor;
    #else
    half3 baseColor = _WaterColor.rgb;
    half  baseAlpha = _WaterColor.a;
    #endif

    // ── Base color ─────────────────────────────────────────────
    #ifdef _USE_REFRACTION
    float2 screenUV   = i.screenPos.xy / i.screenPos.w;
    float2 refrOffset = n.xz * (1.0 - 1.0 / _IOR) * _RefractionScale;
    half3  waterCol   = tex2D(_WoterGrabTex, screenUV + refrOffset).rgb * baseColor;
    half   alpha      = 1.0;
    #else
    half3  waterCol = baseColor;
    half   alpha    = baseAlpha;
    waterCol       *= CalculateWaterLighting(n, l, _LightColor0.rgb);
    #endif

    // ── Specular ───────────────────────────────────────────────
    #ifdef _USE_SPECULAR
    half NdotH = max(0.0, dot(n, normalize(v + l)));
    half spec  = pow(NdotH, _SpecularPower) * _SpecularStrength;
    waterCol  += spec * _SpecularColor.rgb * _LightColor0.rgb;
    #endif

    // ── Reflections (probe + optional SSR) ────────────────────
    #if defined(_USE_REFLECTIONS) || defined(_USE_SSR)
    float3 reflDir = reflect(-v, n);
    #ifdef WOTER_CHEAP_FRESNEL
    half fresnel = CalculateFresnelCheap(NdotV, _FresnelBias, _FresnelScale);
    #else
    half fresnel = CalculateFresnel(NdotV, _FresnelBias, _FresnelScale, _FresnelPow);
    #endif
    // Probe is always the base / SSR miss fallback
    half3 reflCol = SampleReflectionProbe(reflDir);

    #ifdef _USE_SSR
    {
        float3 rayPos = i.worldPos;
        float  stride = _SSRStepLen;
        int    steps  = (int)_SSRSteps;
        [loop]
        for (int s = 0; s < steps; s++)
        {
            rayPos += reflDir * stride;
            stride  *= 1.3;
            float4 clip   = mul(UNITY_MATRIX_VP, float4(rayPos, 1.0));
            if (clip.w <= 0.0) break;
            float4 scrPos = ComputeScreenPos(clip);
            float2 uv     = scrPos.xy / scrPos.w;
            if (uv.x < 0.001 || uv.x > 0.999 || uv.y < 0.001 || uv.y > 0.999) break;
            float sceneD  = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
            float rayD    = scrPos.w;
            if (rayD > sceneD && rayD < sceneD + _SSRThickness)
            {
                // ComputeScreenPos UV matches _CameraDepthTexture; grab tex needs Y-flip on DX
                float2 grabUV = uv;
                #if UNITY_UV_STARTS_AT_TOP
                grabUV.y = 1.0 - uv.y;
                #endif
                reflCol = tex2D(_WoterGrabTex, grabUV).rgb;
                break;
            }
        }
    }
    #endif

    waterCol = lerp(waterCol, reflCol, fresnel * _ReflStrength);
    alpha    = max(alpha, fresnel * _ReflStrength);
    #endif

    // ── Foam (applied last — overrides reflections/specular) ───
    #ifdef _USE_FOAM
    // step(0.001) ensures intersection foam = 0 when depth texture is unavailable (waterDepth < 0)
    float edgeFoam = step(0.001, waterDepth) * saturate(1.0 - waterDepth / max(_IntersectionRange, 0.001));
    half  foamMask = saturate(max(i.foamFactor, (half)(edgeFoam * _IntersectionStrength)));
    waterCol = lerp(waterCol, _FoamColor.rgb, foamMask);
    alpha    = max(alpha, foamMask);
    #endif

    #ifdef _USE_REFRACTION
    fixed4 c = fixed4(waterCol, 1.0);
    #else
    fixed4 c = fixed4(waterCol, alpha * _Opacity);
    #endif
    UNITY_APPLY_FOG(i.fogCoord, c);
    return c;
}

#endif // WOTER_SHODER_PASS_INCLUDED
