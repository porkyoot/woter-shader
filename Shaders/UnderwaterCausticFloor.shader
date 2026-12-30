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
            Name "FORWARD_CAUSTIC_RECEIVER"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "WoterDistortionLut.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                half3 worldNormal : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _DistortionLUT;
            half4 _BaseColor;
            half4 _AltColor;
            half4 _AbsorptionTint;
            half4 _DeepFogColor;
            float _CheckerScale;
            float _WaterSurfaceY;
            float _WaveTiling;
            half _LutMaxCaustic;
            half _CausticIntensity;
            half _ChromaticDispersion;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = (half3)UnityObjectToWorldNormal(v.normal);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half3 n = normalize(i.worldNormal);
                half3 lightDir = normalize((half3)_WorldSpaceLightPos0.xyz);
                half ndotl = saturate(dot(n, lightDir));

                float2 tileCoord = floor(i.worldPos.xz * _CheckerScale);
                float checker = fmod(abs(tileCoord.x + tileCoord.y), 2.0f);
                half3 albedo = lerp(_AltColor.rgb, _BaseColor.rgb, (half)checker);

                float submergence = max(0.0f, _WaterSurfaceY - i.worldPos.y);
                half3 absorbed = lerp(half3(1.0h, 1.0h, 1.0h), _AbsorptionTint.rgb, saturate((half)(submergence * 0.36f)));

                // Project sun ray back to water surface Y; apply subtle sub-texel prismatic dispersion along sun azimuth.
                float2 sunHorizontal = normalize(lightDir.xz + float2(1e-4f, 1e-4f));
                float2 rayProjXz = i.worldPos.xz + (lightDir.xz / max(lightDir.y, 0.25f)) * submergence;
                float2 uv = rayProjXz * _WaveTiling;
                float2 dispVec = sunHorizontal * _ChromaticDispersion;

                half cR = DecodeWoterCaustic(tex2D(_DistortionLUT, uv + dispVec).a, _LutMaxCaustic);
                half cG = DecodeWoterCaustic(tex2D(_DistortionLUT, uv).a, _LutMaxCaustic);
                half cB = DecodeWoterCaustic(tex2D(_DistortionLUT, uv - dispVec).a, _LutMaxCaustic);

                // Smooth Reinhard highlight shoulder prevents per-channel LDR clipping at 4x focal cusps.
                half3 rawCaustic = max(half3(cR, cG, cB) - 0.62h, 0.0h) * _CausticIntensity;
                half3 caustic = rawCaustic / (1.0h + rawCaustic * 0.38h);

                half subMask = saturate((half)(submergence * 4.0f)) * saturate(n.y * 0.72h + 0.28h);
                half3 directLight = (0.30h + 0.70h * ndotl) * _LightColor0.rgb;
                half3 litRgb = albedo * absorbed * (directLight + caustic * subMask * _LightColor0.rgb);

                // When camera itself is submerged, apply gentle horizontal underwater extinction fog.
                if (_WorldSpaceCameraPos.y < _WaterSurfaceY)
                {
                    float dist = length(_WorldSpaceCameraPos - i.worldPos);
                    half fog = saturate(1.0h - (half)exp(-dist * 0.045f));
                    litRgb = lerp(litRgb, _DeepFogColor.rgb, fog);
                }

                return half4(litRgb, 1.0h);
            }
            ENDCG
        }
    }

    Fallback Off
}
