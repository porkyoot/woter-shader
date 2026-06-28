Shader "Woter/WoterShoder PC"
{
    Properties
    {
        [Header(Base Settings)]
        _WaterColor    ("Base Color",     Color)          = (0.2, 0.75, 0.85, 0.8)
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

        [Header(Refraction)]
        [Toggle(_USE_REFRACTION)] _UseRefraction ("Enable Refraction", Float) = 0.0
        _IOR             ("Index of Refraction", Range(1.0, 2.5)) = 1.333
        _RefractionScale ("Distortion Scale",    Range(0, 2.0))   = 0.5

        [Header(Reflections)]
        [Toggle(_USE_REFLECTIONS)] _UseReflections ("Enable Reflections", Float) = 1.0
        _ReflStrength  ("Reflection Strength",  Range(0, 1))  = 0.6
        _FresnelBias   ("Min Reflectivity",      Range(0, 1)) = 0.02
        _FresnelScale  ("Max Reflectivity",      Range(0, 1)) = 1.0
        _FresnelPow    ("Transition Sharpness",  Range(1, 10)) = 5.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        LOD 300

        GrabPass { "_WoterGrabTex" }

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
            #pragma shader_feature_local _USE_REFRACTION
            #include "WoterShoder_Pass.cginc"
            ENDCG
        }
    }
    Fallback "Diffuse"
}
