Shader "Etoile/WoterShoder/UnderwaterCausticFloor"
{
    Properties
    {
        _BaseColor ("Floor Tile Light Color", Color) = (0.64, 0.73, 0.79, 1.0)
        _AltColor ("Floor Tile Dark Color", Color) = (0.44, 0.54, 0.62, 1.0)
        _CheckerScale ("Checker Scale (tiles/m)", Float) = 1.0
        _AbsorptionTint ("Underwater Depth Tint", Color) = (0.24, 0.66, 0.78, 1.0)
        _DeepFogColor ("Underwater Distance Fog", Color) = (0.04, 0.24, 0.38, 1.0)
        _WaterSurfaceY ("Water Surface World Y", Float) = 0.0

        [NoScaleOffset] _DistortionLUT ("Distortion LUT (RG=Slope B=Height A=Caustic)", 2D) = "gray" {}
        _WaveTiling ("Caustic Projection Tiling", Float) = 0.24
        _LutMaxSlope ("LUT Max Encoded Slope", Float) = 0.45
        _LutMaxCaustic ("LUT Max Caustic Irradiance", Float) = 4.0
        _RippleStrength ("Surface Ripple Coupling", Range(0.0, 2.5)) = 1.00
        _WaterIOR ("Water Index of Refraction", Range(1.05, 2.0)) = 1.3333
        _CausticIntensity ("Caustic Strength", Range(0.0, 2.5)) = 0.90
        _ChromaticDispersion ("Prismatic Dispersion", Range(0.0, 0.01)) = 0.0018

        [Header(Dispersive Wave Animation and Wind)]
        [Toggle(_WOTER_ANIMATION_ON)] _EnableAnimation ("Enable Wave Animation", Float) = 1
        _WaveSpeed ("Wave Animation Speed", Range(0.0, 4.0)) = 1.00
        _BasinDepth ("Water Basin Depth H (meters)", Range(0.05, 20.0)) = 2.25
        [Toggle] _EnableWind ("Enable Directional Wind", Float) = 1
        _WindAngleDeg ("Dominant Wind Angle (deg)", Range(0.0, 360.0)) = 28.0
        [HideInInspector] _AnimTimeOffset ("Manual Time Offset", Float) = 0.0

        [Header(Dynamic Water Displacement and Wakes)]
        [Toggle(_WOTER_DYNAMIC_DISPLACEMENT_ON)] _EnableDynamicWaves ("Enable Dynamic Waves & Wakes", Float) = 1
        _DynamicWaveStrength ("Dynamic Wave LUT Strength", Range(0.0, 3.0)) = 1.00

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
    }

    CustomEditor "Is.Pig.WoterShoder.Editor.WoterCausticFloorShaderGui"
    Fallback Off
}
