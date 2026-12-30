Shader "Etoile/WoterShoder/WaterPatternProjector"
{
    Properties
    {
        [Header(Projection Volume and Realism)]
        [KeywordEnum(DepthVolume, SurfaceOverlay)] _ProjectorMode ("Projection Mode", Float) = 0
        _WaterSurfaceY ("Water Surface World Y", Float) = -0.15
        [HDR] _CausticColor ("Reflected Caustic Tint (RGB)", Color) = (0.58, 0.88, 1.00, 1.0)
        _CausticIntensity ("Projected Caustic Intensity", Range(0.0, 4.0)) = 0.72
        _ChromaticDispersion ("Prismatic Dispersion", Range(0.0, 0.015)) = 0.0028
        _HeightAttenuation ("Ceiling Height Falloff", Range(0.0, 0.5)) = 0.075
        _EdgeSoftness ("Volume Box Edge Softness", Range(0.02, 0.45)) = 0.18
        _NormalCutoff ("Surface Angle Cutoff", Range(0.0, 0.8)) = 0.10
        _IndoorBounceStrength ("Indoor Ambient Pool Bounce", Range(0.0, 2.0)) = 0.35
        _SunInfluence ("Scene Sun Light Reactivity", Range(0.0, 2.0)) = 0.55

        [Header(Surface Gradient Distortion LUT)]
        [NoScaleOffset] _DistortionLUT ("Distortion LUT (RG=Slope B=Height A=Caustic)", 2D) = "gray" {}
        _WaveTiling ("Wave Tiling (cycles per meter)", Float) = 0.24
        _LutMaxSlope ("LUT Max Encoded Slope", Float) = 0.45
        _LutMaxCaustic ("LUT Max Caustic Irradiance", Float) = 4.0
        _RippleStrength ("Surface Ripple Coupling", Range(0.0, 2.5)) = 1.00
        _BasinDepth ("Water Basin Depth H (meters)", Range(0.05, 20.0)) = 2.25

        [Header(Directional Wind and Wave Animation)]
        [Toggle] _EnableWind ("Enable Directional Wind", Float) = 1
        _WindAngleDeg ("Dominant Wind Angle (deg)", Range(0.0, 360.0)) = 28.0
        [Toggle(_WOTER_ANIMATION_ON)] _EnableAnimation ("Enable Wave Animation", Float) = 1
        _WaveSpeed ("Wave Animation Speed", Range(0.0, 4.0)) = 1.00
        [HideInInspector] _AnimTimeOffset ("Manual Time Offset", Float) = 0.0

        [Header(Dynamic Water Displacement and Wakes)]
        [Toggle(_WOTER_DYNAMIC_DISPLACEMENT_ON)] _EnableDynamicWaves ("Enable Dynamic Waves & Wakes", Float) = 1
        _DynamicWaveStrength ("Dynamic Wave LUT Strength", Range(0.0, 3.0)) = 1.00

        [Header(Pipeline State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (Front for Depth Volume)", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest (Always for Depth Volume)", Float) = 8

        [HideInInspector] _SyncWithCompanion ("Auto-Sync With Surface Material", Float) = 1
        [HideInInspector] _CompanionGuidA ("Companion Asset GUID Low", Vector) = (0, 0, 0, 0)
        [HideInInspector] _CompanionGuidB ("Companion Asset GUID High", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-8"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
        }

        Pass
        {
            Name "WATER_PATTERN_PROJECTOR"
            Tags { "LightMode" = "ForwardBase" }

            Cull [_Cull]
            ZWrite Off
            ZTest [_ZTest]
            Blend One One

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WOTER_ANIMATION_ON
            #pragma shader_feature_local _WOTER_DYNAMIC_DISPLACEMENT_ON
            #pragma shader_feature_local _PROJECTORMODE_DEPTHVOLUME _PROJECTORMODE_SURFACEOVERLAY

            #include "WoterCausticProjectorPasses.cginc"

            WoterProjectorV2f vert(WoterProjectorAppdata v)
            {
                WoterProjectorV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                return WoterProjectorVert(v);
            }

            half4 frag(WoterProjectorV2f i) : SV_Target
            {
                return WoterProjectorFrag(i);
            }
            ENDCG
        }
    }

    CustomEditor "Is.Pig.WoterShoder.Editor.WoterPatternProjectorShaderGui"
    Fallback Off
}
