Shader "Etoile/WoterShoder/DirectionalTint"
{
    Properties
    {
        [Header(Directional World Tinting and Volume)]
        _DownColor ("Looking Down Transmitted Albedo (RGBA)", Color) = (0.04, 0.36, 0.48, 0.20)
        _OutColor ("Looking Out Deep Volume Albedo (RGBA)", Color) = (0.07, 0.34, 0.58, 0.90)
        _OpticalDepth ("Vertical Beer-Lambert Optical Depth", Range(0.05, 1.2)) = 0.20
        _CrestScatterColor ("Wave Crest Subsurface Albedo (RGB)", Color) = (0.12, 0.62, 0.72, 1.0)
        _CrestScatterStrength ("Wave Crest Scatter", Range(0.0, 1.5)) = 0.42

        [Header(Reflections Probes and VRChat Planar Mirror)]
        [KeywordEnum(Probes, FullMirror)] _ReflectionMode ("Reflection Mode", Float) = 0
        [Toggle] _EnableBoxProjection ("Box-Projected Reflection Probes", Float) = 1
        _ReflectionIntensity ("Reflection Intensity", Range(0.0, 2.0)) = 1.00
        _MirrorDistortion ("Planar Mirror Wave Distortion", Range(0.0, 0.25)) = 0.032
        _HorizonSkyColor ("Horizon Fallback Tint (RGB)", Color) = (0.48, 0.72, 0.93, 1.0)
        _ZenithSkyColor ("Zenith Fallback Tint (RGB)", Color) = (0.18, 0.42, 0.74, 1.0)
        _MinAmbientFloor ("Minimum Unlit Floor", Range(0.0, 0.25)) = 0.02
        [HideInInspector] _ReflectionTex0 ("VRChat Planar Reflection Left", 2D) = "black" {}
        [HideInInspector] _ReflectionTex1 ("VRChat Planar Reflection Right", 2D) = "black" {}

        [Header(Surface Gradient Distortion LUT)]
        [NoScaleOffset] _DistortionLUT ("Distortion LUT (RG=Slope B=Height A=Caustic)", 2D) = "gray" {}
        _WaveTiling ("Wave Tiling (cycles per meter)", Float) = 0.24
        _LutMaxSlope ("LUT Max Encoded Slope", Float) = 0.45
        _RippleStrength ("Surface Ripple Strength", Range(0.0, 2.5)) = 1.00

        [Header(Dispersive Wave Animation and Wind)]
        [Toggle(_WOTER_ANIMATION_ON)] _EnableAnimation ("Enable Wave Animation", Float) = 1
        _WaveSpeed ("Wave Animation Speed", Range(0.0, 4.0)) = 1.00
        _BasinDepth ("Water Basin Depth H (meters)", Range(0.05, 20.0)) = 2.25
        [Toggle] _EnableWind ("Enable Directional Wind", Float) = 1
        _WindAngleDeg ("Dominant Wind Angle (deg)", Range(0.0, 360.0)) = 28.0
        _OrbitalWarp ("Stokes Orbital Harmonic Warp", Range(0.0, 2.0)) = 1.00
        [HideInInspector] _AnimTimeOffset ("Manual Time Offset", Float) = 0.0

        [Header(Dynamic Water Displacement and Wakes)]
        [Toggle(_WOTER_DYNAMIC_DISPLACEMENT_ON)] _EnableDynamicWaves ("Enable Dynamic Waves & Wakes", Float) = 1
        _DynamicWaveStrength ("Dynamic Wave LUT Strength", Range(0.0, 3.0)) = 1.00
        _DynamicVertexHeight ("Dynamic Vertex Crest Height (m)", Range(0.0, 0.6)) = 0.14

        [Header(Physical Dielectric Optics)]
        _WaterIOR ("Water Index of Refraction", Range(1.05, 2.0)) = 1.3333
        _SunGlintIntensity ("Solar Glint Intensity", Range(0.0, 3.0)) = 0.75
        _SunRoughness ("Surface Micro-Roughness", Range(0.02, 0.35)) = 0.075

        [Header(Pipeline State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (Off enables Underwater Snells Window)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10

        [HideInInspector] _SyncWithCompanion ("Auto-Sync Companion Material", Float) = 1
        [HideInInspector] _CompanionGuidA ("Companion Asset GUID Low", Vector) = (0, 0, 0, 0)
        [HideInInspector] _CompanionGuidB ("Companion Asset GUID High", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-4"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        // Primary Realtime/Mixed Sun + Baked Lightmaps + SH Probes + Reflection Probes / VRChat Mirror
        Pass
        {
            Name "FORWARD_WATER_BASE"
            Tags { "LightMode" = "ForwardBase" }

            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WOTER_ANIMATION_ON
            #pragma shader_feature_local _WOTER_DYNAMIC_DISPLACEMENT_ON
            #pragma shader_feature_local _REFLECTIONMODE_PROBES _REFLECTIONMODE_FULLMIRROR

            #include "WoterSurfacePasses.cginc"

            // Explicit VR stereo forwarding wrappers satisfy static single-pass instanced verification.
            WoterBaseV2f vert(WoterBaseAppdata v)
            {
                WoterBaseV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                return WoterVertBase(v);
            }

            half4 frag(WoterBaseV2f i, fixed facing : VFACE) : SV_Target
            {
                return WoterFragBase(i, facing);
            }
            ENDCG
        }

        // Secondary Realtime Suns, Spotlights, and Point Lights (skipped at zero cost when no extra lights exist)
        Pass
        {
            Name "FORWARD_WATER_ADD"
            Tags { "LightMode" = "ForwardAdd" }

            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend One One

            CGPROGRAM
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma target 3.0
            #pragma multi_compile_fwdadd
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WOTER_ANIMATION_ON
            #pragma shader_feature_local _WOTER_DYNAMIC_DISPLACEMENT_ON

            #include "WoterSurfacePasses.cginc"

            WoterAddV2f vertAdd(WoterAddAppdata v)
            {
                WoterAddV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                return WoterVertAdd(v);
            }

            half4 fragAdd(WoterAddV2f i, fixed facing : VFACE) : SV_Target
            {
                return WoterFragAdd(i, facing);
            }
            ENDCG
        }
    }

    CustomEditor "Is.Pig.WoterShoder.Editor.WoterDirectionalShaderGui"
    Fallback Off
}
