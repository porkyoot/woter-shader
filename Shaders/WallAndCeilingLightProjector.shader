Shader "Etoile/WoterShoder/WallAndCeilingLightProjector"
{
    Properties
    {
        [Header(Wall and Ceiling Bounce Settings)]
        [KeywordEnum(DepthVolume, SurfaceOverlay)] _ProjectorMode ("Projector Placement Mode", Float) = 0
        _WaterSurfaceY ("Water Surface Height (World Y)", Float) = -0.15
        [HDR] _CausticColor ("Bounced Light Tint", Color) = (0.58, 0.88, 1.00, 1.0)
        _CausticIntensity ("Bounced Pattern Brightness", Range(0.0, 4.0)) = 0.72
        _ChromaticDispersion ("Rainbow Color Fringe", Range(0.0, 0.015)) = 0.0028
        _HeightAttenuation ("Fade With Height Above Water", Range(0.0, 0.5)) = 0.075
        _EdgeSoftness ("Projector Box Edge Feathering", Range(0.02, 0.45)) = 0.18
        _NormalCutoff ("Hide on Upward Floors", Range(0.0, 0.8)) = 0.10
        _IndoorBounceStrength ("Indoor Ambient Glow Bounce", Range(0.0, 2.0)) = 0.35
        _SunInfluence ("Direct Sunlight Boost", Range(0.0, 2.0)) = 0.55

        [Header(Wave Pattern and Liquid Physics)]
        [NoScaleOffset] _DistortionLUT ("Wave & Caustic Lookup Texture", 2D) = "gray" {}
        _WaveTiling ("Wave Pattern Scale (Repeats/m)", Float) = 0.24
        _LutMaxSlope ("Baked Texture Steepness Limit", Float) = 0.45
        _LutMaxCaustic ("Baked Caustic Brightness Scale", Float) = 4.0
        _RippleStrength ("Wave Ripple Influence", Range(0.0, 2.5)) = 1.00
        _WaterIOR ("Refraction Index (Light Bending)", Range(1.00, 2.20)) = 1.3333
        _Viscosity ("Liquid Viscosity (Thickness)", Range(0.20, 5.00)) = 1.00
        _BasinDepth ("Water Depth (Meters)", Range(0.05, 20.0)) = 2.25

        [Header(Wave Motion and Wind Direction)]
        [Toggle] _EnableWind ("Enable Wind Direction", Float) = 1
        _WindAngleDeg ("Wind Direction Angle (0-360 deg)", Range(0.0, 360.0)) = 28.0
        [Toggle(_WOTER_ANIMATION_ON)] _EnableAnimation ("Animate Waves", Float) = 1
        _WaveSpeed ("Wave Motion Speed", Range(0.0, 4.0)) = 1.00
        [HideInInspector] _AnimTimeOffset ("Manual Time Offset", Float) = 0.0

        [Header(Interactive Ripples and Wakes)]
        [Toggle(_WOTER_DYNAMIC_DISPLACEMENT_ON)] _EnableDynamicWaves ("Enable Player & Object Wakes", Float) = 1
        _DynamicWaveStrength ("Wake Ripple Strength", Range(0.0, 3.0)) = 1.00

        [Header(Shadows and Baked Lighting)]
        [KeywordEnum(Off, Realtime, Baked, RealtimeAndBaked)] _ShadowMode ("Shadow & Light Mode", Float) = 1
        _ShadowStrength ("Shadow Darkness", Range(0.0, 1.0)) = 0.92
        [NoScaleOffset] _BakedShadowMap ("Baked Shadow & Light Map", 2D) = "white" {}
        [HideInInspector] _BakedShadowBounds ("Baked Shadow World XZ Bounds", Vector) = (0, 0, 0, 0)

        [Header(Advanced Rendering and Instancing)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Face Culling (Front = Room Box)", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test (GEqual = Room Box)", Float) = 6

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
            #pragma shader_feature_local _SHADOWMODE_OFF _SHADOWMODE_REALTIME _SHADOWMODE_BAKED _SHADOWMODE_REALTIMEANDBAKED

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
