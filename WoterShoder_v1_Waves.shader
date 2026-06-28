// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder V1 — Basic Gerstner Waves                      ║
// ║  The foundation: vertex-displaced waves, flat color, cheap.  ║
// ║  ~15 ALU vert, ~5 ALU frag. Quest-safe by sheer simplicity.  ║
// ╚═══════════════════════════════════════════════════════════════╝

Shader "Woter/V1 - Waves"
{
    Properties
    {
        _WaterColor    ("Color",          Color)          = (0.15, 0.65, 0.85, 0.8)
        _WaveAmplitude ("Wave Amplitude", Range(0, 5))    = 1.0
        _WaveScale     ("Wave Scale",     Range(0.1, 10)) = 1.0
        _WaveSpeed     ("Wave Speed",     Range(0, 5))    = 1.0
        _WindDir       ("Wind Direction", Vector)         = (0.7, 0.7, 0, 0)
        _WindStrength  ("Wind Strength",  Range(0, 5))    = 1.0
        _Viscosity     ("Viscosity",      Range(0, 0.05)) = 0.002
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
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

            #include "WoterShoder.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _WaterColor;
            float4 _WindDir;
            float  _WindStrength;
            float  _Viscosity;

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
                float3 l = normalize(_WorldSpaceLightPos0.xyz);

                // Ambient from spherical harmonics (skybox / environment)
                float3 ambient = ShadeSH9(float4(n, 1.0));

                // Half-Lambert direct light
                float  NdotL  = dot(n, l) * 0.5 + 0.5;
                float3 direct = NdotL * _LightColor0.rgb;

                // Combine — always visible even without lights
                float3 lighting = max(ambient + direct, 0.08);
                fixed3 col = _WaterColor.rgb * lighting;

                fixed4 c = fixed4(col, _WaterColor.a);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
