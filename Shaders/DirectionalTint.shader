Shader "Etoile/WoterShoder/DirectionalTint"
{
    Properties
    {
        [Header(Directional World Tinting and Volume)]
        _DownColor ("Looking Down Transmitted Tint (RGBA)", Color) = (0.03, 0.30, 0.40, 0.20)
        _OutColor ("Looking Out Grazing Tint (RGBA)", Color) = (0.07, 0.32, 0.56, 0.90)
        _OpticalDepth ("Vertical Beer-Lambert Optical Depth", Range(0.05, 1.2)) = 0.20
        _CrestScatterColor ("Wave Crest Subsurface Tint (RGB)", Color) = (0.10, 0.52, 0.62, 1.0)
        _CrestScatterStrength ("Wave Crest Scatter", Range(0.0, 1.0)) = 0.26

        [Header(Sky Dome Reflection)]
        _HorizonSkyColor ("Horizon Reflection Tint (RGB)", Color) = (0.48, 0.72, 0.93, 1.0)
        _ZenithSkyColor ("Zenith Reflection Tint (RGB)", Color) = (0.18, 0.42, 0.74, 1.0)

        [Header(Surface Gradient Distortion LUT)]
        [NoScaleOffset] _DistortionLUT ("Distortion LUT (RG=Slope B=Height A=Caustic)", 2D) = "gray" {}
        _WaveTiling ("Wave Tiling (cycles per meter)", Float) = 0.24
        _LutMaxSlope ("LUT Max Encoded Slope", Float) = 0.45
        _RippleStrength ("Surface Ripple Strength", Range(0.0, 2.5)) = 1.00

        [Header(Physical Dielectric Optics)]
        _WaterIOR ("Water Index of Refraction", Range(1.05, 2.0)) = 1.3333
        _SunGlintIntensity ("Solar Glint Intensity", Range(0.0, 3.0)) = 0.65
        _SunRoughness ("Surface Micro-Roughness", Range(0.02, 0.35)) = 0.075

        [Header(Pipeline State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (Off enables Underwater Snells Window)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        // Transparent (3000): renders after opaque geometry (2000), cutouts (2450), and skybox (2500).
        // Hardware Early-Z skips occluded fragments; single ForwardBase pass skips ForwardAdd lights.
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "FORWARD_WATER_SURFACE"
            Tags { "LightMode" = "ForwardBase" }

            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "WoterDistortionLut.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 waveUv : TEXCOORD0;
                half3 worldNormal : TEXCOORD1;
                float3 viewVec : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _DistortionLUT;
            half4 _DownColor;
            half4 _OutColor;
            half4 _HorizonSkyColor;
            half4 _ZenithSkyColor;
            half4 _CrestScatterColor;
            half _OpticalDepth;
            float _WaveTiling;
            half _LutMaxSlope;
            half _RippleStrength;
            half _CrestScatterStrength;
            half _WaterIOR;
            half _SunGlintIntensity;
            half _SunRoughness;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.waveUv = worldPos.xz * _WaveTiling;
                o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);
                o.viewVec = _WorldSpaceCameraPos - worldPos;
                return o;
            }

            half4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Dual-scale lookup from the static LUT breaks macro periodicity in 2 taps.
                half4 lutPrimary = tex2D(_DistortionLUT, i.waveUv);
                half4 lutDetail = tex2D(_DistortionLUT, i.waveUv * 2.37f + float2(0.31f, 0.73f));

                half2 combinedSlope = DecodeWoterSlope(lutPrimary.rg, _LutMaxSlope)
                                    + DecodeWoterSlope(lutDetail.rg, _LutMaxSlope) * 0.32h;
                half waveHeight = saturate(lutPrimary.b * 0.72h + lutDetail.b * 0.28h);

                bool frontFace = facing >= 0.0;
                half3 geomN = normalize(i.worldNormal) * (frontFace ? 1.0h : -1.0h);
                half3 n = ReconstructWoterWorldNormal(geomN, combinedSlope, _RippleStrength);
                half3 v = (half3)normalize(i.viewVec);
                half geomCosI = max(saturate(dot(geomN, v)), 0.06h);

                half crestFactor = smoothstep(0.45h, 0.92h, waveHeight) * _CrestScatterStrength;
                half3 downRgb = lerp(_DownColor.rgb, _CrestScatterColor.rgb, crestFactor);

                half3 color;
                half alpha;
                if (frontFace)
                {
                    // Smith-style grazing floor prevents back-tilted foreground wave facets from spiking white.
                    half cosThetaI = max(saturate(dot(n, v)), geomCosI * 0.42h);
                    half fresnel = EvaluateDielectricFresnel(cosThetaI, rcp(_WaterIOR));

                    half slantTransmittance = exp2(-1.442695h * (_OpticalDepth / geomCosI));
                    half volumeOpacity = saturate(1.0h - slantTransmittance);
                    half3 waterVolumeRgb = lerp(downRgb, _OutColor.rgb, volumeOpacity);

                    half3 reflDir = reflect(-v, n);
                    half skyElev = sqrt(saturate(reflDir.y + 0.08h));
                    half3 skyReflRgb = lerp(_HorizonSkyColor.rgb, _ZenithSkyColor.rgb, skyElev);

                    half totalTransmittance = (1.0h - fresnel) * (1.0h - max(volumeOpacity, _DownColor.a));
                    alpha = saturate(1.0h - totalTransmittance * (1.0h - _OutColor.a * 0.12h));
                    half reflWeight = saturate(fresnel / max(alpha, 0.08h));
                    color = lerp(waterVolumeRgb, skyReflRgb, reflWeight * 0.85h);

                    if (_SunGlintIntensity > 0.001h)
                    {
                        float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
                        float uvFootprint = fwidth(i.waveUv.x) + fwidth(i.waveUv.y);
                        float aaRoughness = saturate((float)_SunRoughness + uvFootprint * 0.45f);
                        half spec = EvaluateWaterGgxSpecular((float3)n, normalize(i.viewVec), sunDir, aaRoughness)
                                  * (0.12h + 0.88h * fresnel) * _SunGlintIntensity;
                        half3 glint = (spec / (1.0h + spec * 0.55h)) * _LightColor0.rgb;
                        color += glint;
                        alpha = saturate(alpha + saturate(spec * 0.35h));
                    }
                }
                else
                {
                    // Clean Iteration-1 underwater Snell's Window aesthetic: direct sky transmission inside 48.6 deg,
                    // smooth halo-free transition into rich deep ocean teal-navy TIR outside.
                    half cosThetaI = saturate(dot(n, v));
                    half rawFresnel = EvaluateDielectricFresnel(cosThetaI, _WaterIOR);
                    half aaWidth = max((half)fwidth(cosThetaI) * 2.5h, 0.03h);
                    half fresnel = smoothstep(0.02h, 0.98h + aaWidth, rawFresnel);

                    half3 underTirRgb = lerp(_DownColor.rgb * 0.42h, _OutColor.rgb * 0.52h, crestFactor + 0.28h);
                    color = lerp(downRgb, underTirRgb, fresnel);
                    alpha = lerp(_DownColor.a, 0.985h, fresnel);
                }

                return half4(color, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
