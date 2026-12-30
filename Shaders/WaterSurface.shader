Shader "Etoile/WoterShoder/WaterSurface"
{
    Properties
    {
        [Header(Water Colors and Clarity)]
        [Toggle] _AutoEnvironmentColors ("Auto-Match Colors to Scene", Float) = 1
        _DownColor ("Shallow / Looking-Down Color", Color) = (0.04, 0.36, 0.48, 0.20)
        _OutColor ("Deep / Horizon Water Color", Color) = (0.07, 0.34, 0.58, 0.90)
        _OpticalDepth ("Depth Color Fade (Murkiness)", Range(0.05, 1.2)) = 0.20
        _CrestScatterColor ("Wave Peak Sun-Glow Color", Color) = (0.12, 0.62, 0.72, 1.0)
        _CrestScatterStrength ("Wave Peak Sun-Glow Amount", Range(0.0, 1.5)) = 0.42

        [Header(Reflections Probes and VRChat Mirror)]
        [KeywordEnum(Probes, FullMirror)] _ReflectionMode ("Reflection Quality Mode", Float) = 0
        [Toggle] _EnableBoxProjection ("Match Room Walls (Box Projection)", Float) = 1
        _ReflectionIntensity ("Reflection Brightness", Range(0.0, 2.0)) = 1.00
        _MirrorDistortion ("Mirror Ripple Wobble", Range(0.0, 0.25)) = 0.032
        _HorizonSkyColor ("Horizon Sky Tint", Color) = (0.48, 0.72, 0.93, 1.0)
        _ZenithSkyColor ("Overhead Sky Tint", Color) = (0.18, 0.42, 0.74, 1.0)
        _MinAmbientFloor ("Nighttime Minimum Brightness", Range(0.0, 0.25)) = 0.02
        [HideInInspector] _ReflectionTex0 ("VRChat Planar Reflection Left", 2D) = "black" {}
        [HideInInspector] _ReflectionTex1 ("VRChat Planar Reflection Right", 2D) = "black" {}

        [Header(Wave Pattern and Pool Depth)]
        [NoScaleOffset] _DistortionLUT ("Wave & Caustic Lookup Texture", 2D) = "gray" {}
        _WaveTiling ("Wave Pattern Scale (Repeats/m)", Float) = 0.24
        _LutMaxSlope ("Baked Texture Steepness Limit", Float) = 0.45
        _RippleStrength ("Wave Height & Ripple Strength", Range(0.0, 2.5)) = 1.00

        [Header(Wave Motion and Wind Direction)]
        [Toggle(_WOTER_ANIMATION_ON)] _EnableAnimation ("Animate Waves", Float) = 1
        _WaveSpeed ("Wave Motion Speed", Range(0.0, 4.0)) = 1.00
        _BasinDepth ("Water Depth (Meters)", Range(0.05, 20.0)) = 2.25
        [Toggle] _EnableWind ("Enable Wind Direction", Float) = 1
        _WindAngleDeg ("Wind Direction Angle (0-360 deg)", Range(0.0, 360.0)) = 28.0
        _OrbitalWarp ("Wave Swirl & Chop Detail", Range(0.0, 2.0)) = 1.00
        [HideInInspector] _AnimTimeOffset ("Manual Time Offset", Float) = 0.0

        [Header(Interactive Ripples and Wakes)]
        [Toggle(_WOTER_DYNAMIC_DISPLACEMENT_ON)] _EnableDynamicWaves ("Enable Player & Object Wakes", Float) = 1
        _DynamicWaveStrength ("Wake Ripple Strength", Range(0.0, 3.0)) = 1.00
        _DynamicVertexHeight ("3D Wake Wave Height (Meters)", Range(0.0, 0.6)) = 0.14

        [Header(Liquid Physics and Sun Sparkles)]
        _WaterIOR ("Refraction Index (Light Bending)", Range(1.00, 2.20)) = 1.3333
        _Viscosity ("Liquid Viscosity (Thickness)", Range(0.20, 5.00)) = 1.00
        _SunGlintIntensity ("Sun Sparkle Brightness", Range(0.0, 3.0)) = 0.75
        _SunRoughness ("Sun Sparkle Spread (Smooth to Wide)", Range(0.02, 0.35)) = 0.075

        [Header(Shadows and Baked Lighting)]
        [KeywordEnum(Off, Realtime, Baked, RealtimeAndBaked)] _ShadowMode ("Shadow & Light Mode", Float) = 1
        _ShadowStrength ("Shadow Darkness", Range(0.0, 1.0)) = 0.92
        _ShadowSpecSuppression ("Dim Reflections in Shadow", Range(0.0, 1.0)) = 0.62
        [NoScaleOffset] _BakedShadowMap ("Baked Shadow & Light Map", 2D) = "white" {}
        [HideInInspector] _BakedShadowBounds ("Baked Shadow World XZ Bounds", Vector) = (0, 0, 0, 0)

        [Header(Advanced Rendering and Blending)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Visible Faces (Off = See From Underwater)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend Mode", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend Mode", Float) = 10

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
            #pragma shader_feature_local _SHADOWMODE_OFF _SHADOWMODE_REALTIME _SHADOWMODE_BAKED _SHADOWMODE_REALTIMEANDBAKED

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
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WOTER_ANIMATION_ON
            #pragma shader_feature_local _WOTER_DYNAMIC_DISPLACEMENT_ON
            #pragma shader_feature_local _SHADOWMODE_OFF _SHADOWMODE_REALTIME _SHADOWMODE_BAKED _SHADOWMODE_REALTIMEANDBAKED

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
