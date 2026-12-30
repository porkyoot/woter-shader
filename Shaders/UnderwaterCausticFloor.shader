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
        _LutMaxCaustic ("LUT Max Caustic Irradiance", Float) = 4.0
        _CausticIntensity ("Caustic Strength", Range(0.0, 2.5)) = 0.90
        _ChromaticDispersion ("Prismatic Dispersion", Range(0.0, 0.01)) = 0.0018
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

    Fallback Off
}
