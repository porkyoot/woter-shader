// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder V4 — Interactive Ripples                        ║
// ║  Full-featured PC water: waves + depth + reflections +       ║
// ║  parametric point-source ripples + edge foam.                ║
// ║                                                               ║
// ║  Ripples are analytical — no camera, no render texture.      ║
// ║  Just set _RippleSources[] via Udon/C# when objects touch.   ║
// ╚═══════════════════════════════════════════════════════════════╝

Shader "Woter/V4 - Ripples"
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

        [Header(Ripples)]
        [Toggle] _UseRipples ("Enable Ripples", Float)   = 0.0
        _RippleStrength ("Amplitude",    Range(0, 2))    = 0.5
        _FoamColor      ("Foam Color",   Color)          = (0.9, 0.95, 1.0, 1)
        _FoamThreshold  ("Foam Edge",    Range(0, 1))    = 0.3
        _EdgeFoam       ("Edge Foam",    Range(0, 1))    = 0.1

        [Header(Motion)]
        _WaveAmplitude  ("Wave Amplitude", Range(0, 5))    = 1.0
        _WaveScale      ("Wave Scale",     Range(0.1, 10)) = 1.0
        _WaveSpeed      ("Wave Speed",     Range(0, 5))    = 1.0
        _WindDir        ("Wind Direction", Vector)         = (0.7, 0.7, 0, 0)
        _WindStrength  ("Wind Strength",  Range(0, 5))    = 1.0
        _Viscosity     ("Viscosity",      Range(0, 0.05)) = 0.002
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        LOD 400

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #define WOTER_RIPPLES
            #include "WoterShoder.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _CameraDepthTexture;

            fixed4 _ShallowColor, _DeepColor;
            float  _DepthStrength, _Opacity;
            float  _ReflStrength, _FresnelPow;
            // _RippleStrength, _RippleSources[], _RippleCount declared in .cginc
            fixed4 _FoamColor;
            float  _FoamThreshold, _EdgeFoam;
            float  _UseRipples;
            float4 _WindDir;
            float  _WindStrength, _Viscosity;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos        : SV_POSITION;
                float3 normal     : TEXCOORD0;
                float3 worldPos   : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
                float3 rippleData : TEXCOORD3; // xy = gradient, z = height
                UNITY_FOG_COORDS(4)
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

                // Parametric ripples — displace Y, pass gradient for normals
                RippleOut rip = (RippleOut)0;
                if (_UseRipples > 0.5)
                {
                    rip = ComputeRipples(wp.xz, _Viscosity);
                }
                o.worldPos.y   += rip.height;
                o.rippleData    = float3(rip.grad, rip.height);

                o.pos       = mul(UNITY_MATRIX_VP, float4(o.worldPos, 1.0));
                o.screenPos = ComputeScreenPos(o.pos);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Perturb wave normal with ripple gradient
                float3 n = normalize(i.normal);
                n.xz    -= i.rippleData.xy;
                n        = normalize(n);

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

                // ── Reflection ─────────────────────────────────
                float3 refl   = reflect(-v, n);
                float4 env    = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, refl);
                float3 envCol = DecodeHDR(env, unity_SpecCube0_HDR);

                float fresnel = Fresnel(n, v, _FresnelPow);
                waterCol = lerp(waterCol, envCol, fresnel * _ReflStrength);

                // ── Foam ───────────────────────────────────────
                // Appears at wave crests (high ripple amp) and shallow edges
                float foam = 0.0;
                if (_UseRipples > 0.5)
                {
                    foam = saturate((abs(i.rippleData.z) - _FoamThreshold) * 5.0);
                }
                foam = max(foam, saturate(1.0 - depth * 2.0) * _EdgeFoam);
                waterCol = lerp(waterCol, _FoamColor.rgb, foam);

                // ── Opacity ────────────────────────────────────
                float alpha = lerp(_ShallowColor.a, _DeepColor.a, saturate(depth * _DepthStrength)) * _Opacity;
                alpha = max(alpha, fresnel * _ReflStrength);
                alpha = max(alpha, foam * _FoamColor.a);

                fixed4 c = fixed4(waterCol, alpha);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
