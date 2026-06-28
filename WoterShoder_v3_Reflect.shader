// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder V3 — Reflections                                ║
// ║  Adds cubemap reflections from scene probe + Schlick Fresnel ║
// ║  +1 cubemap sample, ~8 ALU over V2. Still very cheap.        ║
// ╚═══════════════════════════════════════════════════════════════╝

Shader "Woter/V3 - Reflect"
{
    Properties
    {
        [Header(Color)]
        _ShallowColor  ("Shallow Color", Color)          = (0.2, 0.75, 0.85, 0.8)
        _DeepColor     ("Deep Color",    Color)          = (0.05, 0.2, 0.45, 0.95)
        _DepthStrength ("Depth Falloff", Range(0.01, 5)) = 0.5
        _Opacity       ("Max Opacity",   Range(0, 1))    = 1.0

        [Header(Reflection)]
        _ReflStrength  ("Strength",      Range(0, 1))    = 0.6
        _FresnelPow    ("Fresnel Power", Range(1, 10))   = 4.0

        [Header(Motion)]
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
        LOD 300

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

            sampler2D _CameraDepthTexture;

            fixed4 _ShallowColor, _DeepColor;
            float  _DepthStrength, _Opacity;
            float  _ReflStrength, _FresnelPow;
            float4 _WindDir;
            float  _WindStrength, _Viscosity;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos       : SV_POSITION;
                float3 normal    : TEXCOORD0;
                float3 worldPos  : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                UNITY_FOG_COORDS(3)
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

                o.pos       = mul(UNITY_MATRIX_VP, float4(o.worldPos, 1.0));
                o.screenPos = ComputeScreenPos(o.pos);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);

                // ── Depth ──────────────────────────────────────
                float2 suv   = i.screenPos.xy / i.screenPos.w;
                float  scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, suv));
                float  depth = max(0, scene - i.screenPos.w);

                // ── Water color (Beer's Law) ───────────────────
                float3 waterCol = BeerAbsorb(_ShallowColor.rgb, _DeepColor.rgb,
                                             depth, _DepthStrength);
                float3 ambient  = ShadeSH9(float4(n, 1.0));
                float3 lighting = max(ambient + (dot(n, l) * 0.5 + 0.5) * _LightColor0.rgb, 0.08);
                waterCol *= lighting;

                // ── Reflection (scene probe) ───────────────────
                float3 refl   = reflect(-v, n);
                float4 env    = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, refl);
                float3 envCol = DecodeHDR(env, unity_SpecCube0_HDR);

                float fresnel = Fresnel(n, v, _FresnelPow);
                waterCol = lerp(waterCol, envCol, fresnel * _ReflStrength);

                // ── Opacity ────────────────────────────────────
                float alpha = lerp(_ShallowColor.a, _DeepColor.a, saturate(depth * _DepthStrength)) * _Opacity;
                alpha = max(alpha, fresnel * _ReflStrength); // reflective = visible

                fixed4 c = fixed4(waterCol, alpha);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
