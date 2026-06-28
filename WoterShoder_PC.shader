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

        [Header(Detail Ripples Feature)]
        [Toggle(_USE_DETAIL_WAVES)] _UseDetailWaves ("Enable Detail Ripples", Float) = 0.0
        _DetailAmplitude ("Detail Amplitude", Range(0, 2)) = 1.0
        _DetailScale     ("Detail Scale",     Range(0.1, 5)) = 1.0
        _DetailSpeed     ("Detail Speed",     Range(0, 5)) = 1.5


        [Header(Reflection Feature)]
        [Toggle(_USE_REFLECTIONS)] _UseReflections ("Enable Reflections", Float) = 1.0
        _ReflStrength  ("Reflection Strength", Range(0, 1)) = 0.6
        _FresnelPow    ("Fresnel Power", Range(1, 10))   = 4.0
        [Toggle(_USE_SSR)] _UseSSR ("Enable SSR (Realtime)", Float) = 0.0
        _SSRSteps      ("SSR Ray Steps", Range(8, 32)) = 16.0
        _SSRAmp        ("SSR Distortion Strength", Range(0, 2)) = 0.5
        [Toggle(_DEBUG_SSR)] _DebugSSR ("Debug SSR (Diagnostics)", Float) = 0.0

        [Header(Planar Reflections Feature)]
        [Toggle(_USE_PLANAR)] _UsePlanar ("Enable Planar Reflections (Requires Script)", Float) = 0.0
        _PlanarStrength ("Planar Strength", Range(0, 1)) = 0.8
        [HideInInspector] _LeftReflectionTex ("Left Eye Reflection Texture", 2D) = "white" {}
        [HideInInspector] _RightReflectionTex ("Right Eye Reflection Texture", 2D) = "white" {}

        [Header(Dynamics Feature)]
        [Toggle(_USE_DYNAMICS)] _UseDynamics ("Enable Dynamics (Requires Manager)", Float) = 0.0
        _RippleStrength ("Dynamic Amplitude", Range(0, 2)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        LOD 300

        GrabPass
        {
            "_GrabTexture"
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing


            #pragma shader_feature _USE_REFLECTIONS
            #pragma shader_feature _USE_DYNAMICS
            #pragma shader_feature _USE_DETAIL_WAVES
            #pragma shader_feature _USE_SSR
            #pragma shader_feature _DEBUG_SSR
            #pragma shader_feature _USE_PLANAR

            #define _USE_DYNAMICS
            #include "WoterShoder.cginc"
            #include "AutoLight.cginc"


            UNITY_DECLARE_SCREENSPACE_TEXTURE(_GrabTexture);
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float _UseSSR;
            float _SSRSteps;
            float _SSRAmp;
            float _DebugSSR;
            sampler2D _LeftReflectionTex;
            sampler2D _RightReflectionTex;
            float _PlanarStrength;
            float _UseDynamics;

            #ifdef _USE_SSR
            float4 TraceSSR(float3 worldPos, float3 reflDir, float3 normal)
            {
                // Convert positions to view space
                float3 vsPos = mul(UNITY_MATRIX_V, float4(worldPos, 1.0)).xyz;
                float3 vsNormal = mul((float3x3)UNITY_MATRIX_V, normal);
                
                // Distort view space reflection vector using normal perturbations to simulate wave ripples
                float3 vsRayDir = reflect(normalize(vsPos), vsNormal);
                vsRayDir.xy += vsNormal.xy * 0.05 * _SSRAmp;
                vsRayDir = normalize(vsRayDir);
                
                int steps = (int)_SSRSteps;
                float prevDist = 0.0;
                float4 hitCol = float4(0, 0, 0, 0);
                
                [loop]
                for (int idx = 1; idx <= steps; idx++)
                {
                    // Quadratic step progression: high precision close-up, wide coverage far away
                    float stepDist = 0.12 * idx * (1.0 + idx * 0.06);
                    float thickness = (stepDist - prevDist) * 1.5;
                    
                    float3 currentPos = vsPos + vsRayDir * stepDist;
                    prevDist = stepDist;
                    
                    // Project to screen space
                    float4 clipPos = mul(UNITY_MATRIX_P, float4(currentPos, 1.0));
                    float4 screenPos = ComputeScreenPos(clipPos);
                    float2 uv = screenPos.xy / screenPos.w;
                    
                    // Cull out-of-screen rays
                    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)
                        break;
                        
                    float rawDepth = SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0));
                    float sceneDepth = LinearEyeDepth(rawDepth);
                    
                    float rayDepth = -currentPos.z;
                    float depthDiff = sceneDepth - rayDepth;
                    
                    // Intersect check with dynamic thickness to prevent ray skipping
                    if (depthDiff < 0.0 && depthDiff > -thickness)
                    {
                        float3 color = float3(0, 0, 0);
                        #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                        color = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_GrabTexture, uv).rgb;
                        #else
                        color = tex2Dlod(_GrabTexture, float4(uv, 0, 0)).rgb;
                        #endif
                        
                        // Screen edge fade to prevent harsh borders
                        float2 edge = smoothstep(0.0, 0.1, uv) * smoothstep(1.0, 0.9, uv);
                        float fade = edge.x * edge.y;
                        
                        hitCol = float4(color, fade);
                        break;
                    }
                }
                return hitCol;
            }
            #endif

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
                #ifdef _USE_DYNAMICS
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

                #ifdef _USE_DYNAMICS
                RippleOut rip = (RippleOut)0;
                if (_UseDynamics > 0.5)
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

                float3 n = i.normal;
                float2 wd = normalize(_WindDir.xy);
                #ifdef _USE_DETAIL_WAVES
                n.xz    -= CalculateDetailNoiseGradient(i.worldPos.xz, _Time.y * _DetailSpeed, i.worldPos);
                #endif

                #ifdef _USE_DYNAMICS
                n.xz    -= i.rippleData.xy;
                #endif

                n = normalize(n);

                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);

                // ── Color & Opacity (SRP) ──
                float3 waterCol = _WaterColor.rgb;
                float  alpha    = _WaterColor.a;
                float  fresnel  = CalculateFresnel(n, v, _FresnelPow);

                #ifdef _DEBUG_SSR
                if (_DebugSSR > 0.5)
                {
                    float2 debug_suv = i.screenPos.xy / i.screenPos.w;
                    float3 debug_grab = tex2D(_GrabTexture, debug_suv).rgb;
                    float debug_raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, debug_suv);
                    float debug_scene = LinearEyeDepth(debug_raw);
                    
                    if (debug_suv.x < 0.5)
                    {
                        return fixed4(debug_grab, 1.0); // Show what GrabPass captures
                    }
                    else
                    {
                        return fixed4(saturate(debug_scene * 0.1), saturate(i.screenPos.w * 0.1), 0.0, 1.0); // Show depth comparison
                    }
                }
                #endif

                // ── Lighting (SRP) ──
                waterCol *= CalculateWaterLighting(n, l, _LightColor0.rgb);

                // ── Reflections (SRP) ──
                #ifdef _USE_PLANAR
                float4 projUV = i.screenPos;
                projUV.xy += n.xz * 0.02 * _DetailScale;

                float3 reflCol = float3(0, 0, 0);
                #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                reflCol = (unity_StereoEyeIndex == 0) ? tex2Dproj(_LeftReflectionTex, projUV).rgb : tex2Dproj(_RightReflectionTex, projUV).rgb;
                #else
                reflCol = tex2Dproj(_LeftReflectionTex, projUV).rgb;
                #endif

                waterCol = lerp(waterCol, reflCol, fresnel * _PlanarStrength);
                alpha    = max(alpha, fresnel * _PlanarStrength);
                #else
                #ifdef _USE_REFLECTIONS
                float3 refl   = reflect(-v, n);
                float3 envCol = SampleReflectionProbe(refl);

                #ifdef _USE_SSR
                if (_UseSSR > 0.5)
                {
                    float4 ssrCol = TraceSSR(i.worldPos, refl, n);
                    envCol = lerp(envCol, ssrCol.rgb, ssrCol.a);
                }
                #endif

                waterCol = lerp(waterCol, envCol, fresnel * _ReflStrength);
                alpha    = max(alpha, fresnel * _ReflStrength);
                #endif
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
