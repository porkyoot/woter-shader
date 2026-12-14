Shader "Woter/WoterShoder Quest"
{
    Properties
    {
        [Header(Base Settings)]
        _WaterColor    ("Shallow Color",  Color)          = (0.15, 0.65, 0.85, 0.8)
        _Opacity       ("Max Opacity",    Range(0, 1))    = 1.0

        [Header(Waves)]
        _WaveAmplitude ("Wave Amplitude", Range(0, 5))    = 1.0
        _WaveScale     ("Wave Scale",     Range(0.1, 10)) = 1.0
        _WaveSpeed     ("Wave Speed",     Range(0, 5))    = 1.0
        _WindDir       ("Wind Direction", Vector)         = (0.7, 0.7, 0, 0)
        _WindStrength  ("Wind Strength",  Range(0, 5))    = 1.0
        _Viscosity     ("Viscosity",      Range(0, 0.05)) = 0.002

        [Header(Ripples)]
        [Toggle(_USE_RIPPLES)] _UseRipples ("Enable Ripples", Float) = 0.0
        _RippleAmplitude ("Ripple Amplitude", Range(0, 2))   = 1.0
        _RippleScale     ("Ripple Scale",     Range(0.1, 5)) = 1.0
        _RippleSpeed     ("Ripple Speed",     Range(0, 5))   = 1.5

        [Header(Depth Color)]
        [Toggle(_USE_DEPTH)] _UseDepth ("Enable Depth Color", Float) = 0.0
        _DeepColor    ("Deep Color",  Color)         = (0.0, 0.2, 0.45, 1.0)
        _DepthRange   ("Depth Range", Range(0.1, 20)) = 5.0
        _DepthEdgeFade ("Edge Fade",  Range(0, 2))   = 0.5

        [Header(Foam)]
        [Toggle(_USE_FOAM)] _UseFoam ("Enable Foam", Float) = 0.0
        _FoamColor            ("Foam Color",            Color)          = (0.9, 0.95, 1.0, 1.0)
        _FoamCrestThreshold   ("Crest Threshold",       Range(0, 2))    = 0.3
        _FoamCrestRange       ("Crest Blend Range",     Range(0.01, 1)) = 0.2
        _IntersectionRange    ("Intersection Range",    Range(0, 5))    = 0.5
        _IntersectionStrength ("Intersection Strength", Range(0, 1))    = 0.8

        [Header(Specular)]
        [Toggle(_USE_SPECULAR)] _UseSpecular ("Enable Specular", Float) = 1.0
        _SpecularColor    ("Specular Color",    Color)        = (1, 1, 1, 1)
        _SpecularPower    ("Shininess",         Range(1, 512)) = 64.0
        _SpecularStrength ("Specular Strength", Range(0, 2))   = 0.4

        [Header(Reflections)]
        [Toggle(_USE_REFLECTIONS)] _UseReflections ("Enable Reflections", Float) = 1.0
        _ReflStrength  ("Reflection Strength", Range(0, 1)) = 0.5
        _FresnelBias   ("Min Reflectivity",    Range(0, 1)) = 0.02
        _FresnelScale  ("Max Reflectivity",    Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"  = "Transparent"
            "Queue"       = "Transparent"
            "VRCFallback" = "Standard"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        LOD 150

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_REFLECTIONS
            #pragma shader_feature_local _USE_RIPPLES
            #pragma shader_feature_local _USE_SPECULAR
            #pragma shader_feature_local _USE_DEPTH
            #pragma shader_feature_local _USE_FOAM
            #define WOTER_WAVE_COUNT 2
            #define WOTER_CHEAP_FRESNEL
            #include "WoterShoder_Pass.cginc"
            ENDCG
        }
    }
    Fallback "VRChat/Mobile/Diffuse"
}
