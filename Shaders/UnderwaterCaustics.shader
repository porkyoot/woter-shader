Shader "Etoile/WoterShoder/UnderwaterCaustics"
{
    Properties
    {
        [Header(Pool Floor Colors and Underwater Fog)]
        _BaseColor ("Floor Light Tile Color", Color) = (0.64, 0.73, 0.79, 1.0)
        _AltColor ("Floor Dark Tile Color", Color) = (0.44, 0.54, 0.62, 1.0)
        _CheckerScale ("Tile Pattern Size (Tiles/m)", Float) = 1.0
        _AbsorptionTint ("Underwater Light Filter Tint", Color) = (0.24, 0.66, 0.78, 1.0)
        _DeepFogColor ("Underwater Distance Fog Color", Color) = (0.04, 0.24, 0.38, 1.0)
        _WaterSurfaceY ("Water Surface Height (World Y)", Float) = 0.0

        [Header(Underwater Light Patterns and Liquid Physics)]
        [NoScaleOffset] _DistortionLUT ("Wave & Caustic Lookup Texture", 2D) = "gray" {}
        _WaveTiling ("Light Pattern Scale (Repeats/m)", Float) = 0.24
        _LutMaxSlope ("Baked Texture Steepness Limit", Float) = 0.45
        _LutMaxCaustic ("Baked Caustic Brightness Scale", Float) = 4.0
        _RippleStrength ("Wave Ripple Influence", Range(0.0, 2.5)) = 1.00
        _WaterIOR ("Refraction Index (Light Bending)", Range(1.00, 2.20)) = 1.3333
        _Viscosity ("Liquid Viscosity (Thickness)", Range(0.20, 5.00)) = 1.00
        _CausticIntensity ("Underwater Light Pattern Brightness", Range(0.0, 2.5)) = 0.90
        _ChromaticDispersion ("Rainbow Color Fringe", Range(0.0, 0.01)) = 0.0018

        [Header(Wave Motion and Wind Direction)]
        [Toggle(_WOTER_ANIMATION_ON)] _EnableAnimation ("Animate Waves", Float) = 1
        _WaveSpeed ("Wave Motion Speed", Range(0.0, 4.0)) = 1.00
        _BasinDepth ("Water Depth (Meters)", Range(0.05, 20.0)) = 2.25
        [Toggle] _EnableWind ("Enable Wind Direction", Float) = 1
        _WindAngleDeg ("Wind Direction Angle (0-360 deg)", Range(0.0, 360.0)) = 28.0
        [HideInInspector] _AnimTimeOffset ("Manual Time Offset", Float) = 0.0

        [Header(Interactive Ripples and Wakes)]
        [Toggle(_WOTER_DYNAMIC_DISPLACEMENT_ON)] _EnableDynamicWaves ("Enable Player & Object Wakes", Float) = 1
        _DynamicWaveStrength ("Wake Ripple Strength", Range(0.0, 3.0)) = 1.00

        [Header(Shadows and Baked Lighting)]
        [KeywordEnum(Off, Realtime, Baked, RealtimeAndBaked)] _ShadowMode ("Shadow & Light Mode", Float) = 1
        _ShadowStrength ("Shadow Darkness", Range(0.0, 1.0)) = 0.92
        [NoScaleOffset] _BakedShadowMap ("Baked Shadow & Light Map", 2D) = "white" {}
        [HideInInspector] _BakedShadowBounds ("Baked Shadow World XZ Bounds", Vector) = (0, 0, 0, 0)

        [HideInInspector] _SyncWithCompanion ("Auto-Sync Companion Material", Float) = 1
        [HideInInspector] _CompanionGuidA ("Companion Asset GUID Low", Vector) = (0, 0, 0, 0)
        [HideInInspector] _CompanionGuidB ("Companion Asset GUID High", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "FORWARD_CAUSTIC_BASE"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WOTER_ANIMATION_ON
            #pragma shader_feature_local _WOTER_DYNAMIC_DISPLACEMENT_ON
            #pragma shader_feature_local _SHADOWMODE_OFF _SHADOWMODE_REALTIME _SHADOWMODE_BAKED _SHADOWMODE_REALTIMEANDBAKED

            #include "WoterCausticFloorPasses.cginc"

            CausticBaseV2f vert(CausticBaseAppdata v)
            {
                CausticBaseV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                return CausticVertBase(v);
            }

            half4 frag(CausticBaseV2f i) : SV_Target
            {
                return CausticFragBase(i);
            }
            ENDCG
        }

        Pass
        {
            Name "FORWARD_CAUSTIC_ADD"
            Tags { "LightMode" = "ForwardAdd" }

            Blend One One
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma target 3.0
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_instancing
            #pragma shader_feature_local _WOTER_ANIMATION_ON
            #pragma shader_feature_local _WOTER_DYNAMIC_DISPLACEMENT_ON
            #pragma shader_feature_local _SHADOWMODE_OFF _SHADOWMODE_REALTIME _SHADOWMODE_BAKED _SHADOWMODE_REALTIMEANDBAKED

            #include "WoterCausticFloorPasses.cginc"

            CausticAddV2f vertAdd(CausticAddAppdata v)
            {
                CausticAddV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                return CausticVertAdd(v);
            }

            half4 fragAdd(CausticAddV2f i) : SV_Target
            {
                return CausticFragAdd(i);
            }
            ENDCG
        }

        // Writes opaque floor/deck/ramp depth into _CameraDepthTexture and casts proper shadows,
        // preventing depth-volume projectors behind walls or decks from bleeding through.
        Pass
        {
            Name "SHADOW_CASTER"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct ShadowAppdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowV2f
            {
                V2F_SHADOW_CASTER;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ShadowV2f vertShadow(ShadowAppdata v)
            {
                ShadowV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 fragShadow(ShadowV2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }

    CustomEditor "Is.Pig.WoterShoder.Editor.WoterCausticFloorShaderGui"
    Fallback Off
}
