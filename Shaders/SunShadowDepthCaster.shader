Shader "Hidden/WoterShoder/SunShadowDepthCaster"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Back
        ZWrite On
        ZTest LEqual

        Pass
        {
            Name "WOTER_SUN_DEPTH_CASTER"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            float _WoterSunOrthoFar;

            struct DepthAppdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthV2f
            {
                float4 pos : SV_POSITION;
                float linearDepth01 : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthV2f vert(DepthAppdata v)
            {
                DepthV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(DepthV2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.pos = UnityObjectToClipPos(v.vertex);
                float viewZ = -UnityObjectToViewPos(v.vertex).z;
                o.linearDepth01 = saturate(viewZ / max(_WoterSunOrthoFar, 1.0f));
                return o;
            }

            float4 frag(DepthV2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(i.linearDepth01, 0.0f, 0.0f, 1.0f);
            }
            ENDCG
        }
    }

    Fallback Off
}
