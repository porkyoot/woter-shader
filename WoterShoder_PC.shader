// ╔═══════════════════════════════════════════════════════════════╗
// ║  WoterShoder PC — High-End Desktop Water                     ║
// ║  Combines Waves, Depth-based Transparency, Reflections, and    ║
// ║  Interactive Ripples into a single shader.                   ║
// ║  Toggle features on/off in the material inspector as needed.  ║
// ╚═══════════════════════════════════════════════════════════════╝

Shader "Woter/WoterShoder PC"
{
    Properties
    {
        [Header(Base Settings)]
        _WaterColor    ("Base (Shallow) Color", Color)    = (0.2, 0.75, 0.85, 0.8)
        _Opacity       ("Max Opacity",   Range(0, 1))    = 1.0

        [Header(Waves Settings)]
        _WaveAmplitude ("Wave Amplitude", Range(0, 5))    = 1.0
        _WaveScale     ("Wave Scale",     Range(0.1, 10)) = 1.0
        _WaveSpeed     ("Wave Speed",     Range(0, 5))    = 1.0
        _WindDir       ("Wind Direction", Vector)         = (0.7, 0.7, 0, 0)
        _WindStrength  ("Wind Strength",  Range(0, 5))    = 1.0
        _Viscosity     ("Viscosity",      Range(0, 0.05)) = 0.002

        [Header(Depth Feature)]
        [Toggle(_USE_DEPTH)] _UseDepth ("Enable Depth Blending", Float) = 1.0
        _DeepColor     ("Deep Color",    Color)          = (0.05, 0.2, 0.45, 0.95)
        _DepthStrength ("Depth Falloff", Range(0.01, 5)) = 0.5

        [Header(Reflection Feature)]
        [Toggle(_USE_REFLECTIONS)] _UseReflections ("Enable Reflections", Float) = 1.0
        _ReflStrength  ("Reflection Strength", Range(0, 1)) = 0.6
        _FresnelPow    ("Fresnel Power", Range(1, 10))   = 4.0

        [Header(Ripple Feature)]
        [Toggle(_USE_RIPPLES)] _UseRipples ("Enable Ripples (Requires Manager)", Float) = 0.0
        _RippleStrength ("Ripple Amplitude", Range(0, 2)) = 0.5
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

            #pragma shader_feature _USE_DEPTH
            #pragma shader_feature _USE_REFLECTIONS
            #pragma shader_feature _USE_RIPPLES

            #define WOTER_RIPPLES
            #include "WoterShoder.cginc"
            #include "AutoLight.cginc"

            sampler2D _CameraDepthTexture;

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
                #ifdef _USE_RIPPLES_ON
                float3 rippleData : TEXCOORD3; // xy = gradient, z = height
                #endif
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

                #ifdef _USE_RIPPLES_ON
                RippleOut rip = (RippleOut)0;
                if (_UseRipples > 0.5)
                {
                    rip = ComputeRipples(wp.xz, _Viscosity);
                }
                o.worldPos.y   += rip.height;
                o.rippleData    = float3(rip.grad, rip.height);
                #endif

                o.pos       = mul(UNITY_MATRIX_VP, float4(o.worldPos, 1.0));
                o.screenPos = ComputeScreenPos(o.pos);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normal);
                #ifdef _USE_RIPPLES_ON
                n.xz    -= i.rippleData.xy;
                n        = normalize(n);
                #endif

                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);

                // ── Color & Opacity (SRP) ──
                float3 waterCol = _WaterColor.rgb;
                float  alpha    = _WaterColor.a;

                #ifdef _USE_DEPTH_ON
                float2 suv   = i.screenPos.xy / i.screenPos.w;
                float  scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, suv));
                float  depth = max(0, scene - i.screenPos.w);

                waterCol = BeerAbsorb(_WaterColor.rgb, _DeepColor.rgb, depth, _DepthStrength);
                alpha    = lerp(_WaterColor.a, _DeepColor.a, saturate(depth * _DepthStrength));
                #endif

                // ── Lighting (SRP) ──
                waterCol *= CalculateWaterLighting(n, l, _LightColor0.rgb);

                // ── Reflections (SRP) ──
                #ifdef _USE_REFLECTIONS_ON
                float3 refl   = reflect(-v, n);
                float4 env    = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, refl);
                float3 envCol = DecodeHDR(env, unity_SpecCube0_HDR);

                float fresnel = CalculateFresnel(n, v, _FresnelPow);
                waterCol = lerp(waterCol, envCol, fresnel * _ReflStrength);
                alpha    = max(alpha, fresnel * _ReflStrength);
                #endif

                fixed4 c = fixed4(waterCol, alpha * _Opacity);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
