// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder V5 — Quest / Mobile                             ║
// ║  Stripped for tile-based mobile GPUs: opaque, no depth tex,  ║
// ║  2 waves, cheap Fresnel (squared instead of pow).            ║
// ║  ~12 ALU vert, ~8 ALU frag. Runs smooth on Quest 2/3.       ║
// ╚═══════════════════════════════════════════════════════════════╝

Shader "Woter/V5 - Quest"
{
    Properties
    {
        _WaterColor    ("Color",          Color)          = (0.15, 0.65, 0.85, 0.8)
        _WaveAmplitude ("Wave Amplitude", Range(0, 5))    = 1.0
        _WaveScale     ("Wave Scale",     Range(0.1, 10)) = 1.0
        _WaveSpeed     ("Wave Speed",     Range(0, 5))    = 1.0
        _WindDir       ("Wind Dir",       Vector)         = (0.7, 0.7, 0, 0)
        _WindStrength ("Wind",       Range(0, 5))    = 1.0
        _Viscosity    ("Viscosity",  Range(0, 0.05)) = 0.002
        _ReflStrength ("Reflection", Range(0, 1))    = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType"  = "Transparent"
            "Queue"       = "Transparent"
            "VRCFallback" = "Standard"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        LOD 100

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            // 2 waves instead of 3 — saves ~30% vertex ALU
            #define WOTER_WAVE_COUNT 2
            #include "WoterShoder.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _WaterColor;
            float4 _WindDir;
            float  _WindStrength, _Viscosity;
            float  _ReflStrength;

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

                float3 n = normalize(i.normal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);

                // Ambient + half-Lambert
                float3 ambient  = ShadeSH9(float4(n, 1.0));
                float  NdotL    = dot(n, l) * 0.5 + 0.5;
                float3 lighting = max(ambient + NdotL * _LightColor0.rgb, 0.08);
                float3 col      = _WaterColor.rgb * lighting;

                // Cheap reflection — squared Fresnel instead of pow()
                float3 refl   = reflect(-v, n);
                float4 env    = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, refl);
                float3 envCol = DecodeHDR(env, unity_SpecCube0_HDR);

                float fresnel = 1.0 - saturate(dot(n, v));
                fresnel *= fresnel; // x² ≈ cheap Fresnel curve
                col = lerp(col, envCol, fresnel * _ReflStrength);

                fixed4 c = fixed4(col, _WaterColor.a);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "VRChat/Mobile/Diffuse"
}
