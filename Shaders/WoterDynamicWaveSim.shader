Shader "Hidden/WoterShoder/DynamicWaveSim"
{
    Properties
    {
        _MainTex ("Wave State (R=currHeight, G=prevHeight)", 2D) = "black" {}
        _WavePropagation ("CFL-Clamped Propagation c^2", Range(0.01, 0.42)) = 0.28
        _WaveDamping ("Viscous Attenuation Damping", Range(0.85, 0.997)) = 0.990
        _EdgeBounce ("Mesh Edge Reflection (0=Absorb, 1=Bounce)", Range(0.0, 1.0)) = 1.0
        _CausticFocusScale ("Dynamic Caustic Curvature Scale", Range(0.1, 6.0)) = 2.00
        _SlopeScale ("Dynamic LUT Slope Scale", Range(0.1, 8.0)) = 2.80
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        // Pass 0: Economical Isotropic 9-tap Verlet 2D Wave Equation + Neumann Edge Bounce + Zero-Exp Swept Bow Wave
        Pass
        {
            Name "WOTER_DYNAMIC_WAVE_STEP"

            CGPROGRAM
            #pragma vertex vertSim
            #pragma fragment fragStep
            #pragma target 3.0

            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _WavePropagation;
            float _WaveDamping;
            float _EdgeBounce;

            int _WoterWakeCount;
            float4 _WoterWakeSegs[8];   // (prevU, prevV, currU, currV)
            float4 _WoterWakeParams[8]; // (radiusUv, strength, bowBias, active)

            struct SimAppdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SimV2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            SimV2f vertSim(SimAppdata v)
            {
                SimV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(SimV2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // Ultra-fast zero-exp rational bell kernel: 1 / (1 + x^2)^2 (smooth C^inf, ~5x faster than exp()).
            inline float FastBell(float d2)
            {
                float inv = rcp(1.0f + d2);
                return inv * inv;
            }

            // Continuous swept hull depression + forward leading bow wave crest (no static concentric ring).
            float EvaluateSweptWake(float2 uv, float4 seg, float4 prm)
            {
                float radius = max(prm.x, 0.005f);
                float invR = rcp(radius);
                float2 prevUv = seg.xy;
                float2 currUv = seg.zw;
                float2 ab = currUv - prevUv;
                float segLenSq = dot(ab, ab);
                float segLen = sqrt(segLenSq);

                float t = segLenSq > 1e-10f ? saturate(dot(uv - prevUv, ab) / segLenSq) : 1.0f;
                float2 closest = prevUv + ab * t;
                float2 diff = (uv - closest) * invR;
                float d2 = dot(diff, diff);

                // Smooth compact hull depression along swept path (bounded cutoff at 3.5R for zero far noise).
                float trough = -FastBell(d2 * 1.45f) * saturate(1.0f - d2 * 0.08f);
                float impulse = trough * prm.y;

                // Asymmetric leading bow wave pile-up strictly ahead of the moving nose.
                if (segLen > 1e-5f && prm.z > 1e-4f)
                {
                    float2 fwd = ab / segLen;
                    float2 right = float2(-fwd.y, fwd.x);
                    float2 relNose = (uv - currUv) * invR;
                    float fwdCoord = dot(relNose, fwd) - 0.85f;
                    float latCoord = dot(relNose, right) * 0.68f;
                    float bowD2 = fwdCoord * fwdCoord * 1.35f + latCoord * latCoord * 1.15f;
                    float bowCrest = FastBell(bowD2) * saturate(1.0f - bowD2 * 0.09f);
                    float speedScale = saturate(segLen * invR * 1.35f + 0.25f);
                    impulse += bowCrest * prm.y * prm.z * speedScale;
                }

                return clamp(impulse, -1.0f, 1.0f);
            }

            float4 fragStep(SimV2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.uv;
                float2 dx = float2(_MainTex_TexelSize.x, 0.0f);
                float2 dy = float2(0.0f, _MainTex_TexelSize.y);

                float2 state = tex2D(_MainTex, uv).rg;
                float hCurr = state.r;
                float hPrev = state.g;

                // Clamp addressing provides exact zero-flux Neumann rigid-wall reflection (dh/dn = 0) at mesh edges.
                float cardinal = tex2D(_MainTex, uv - dx).r + tex2D(_MainTex, uv + dx).r
                               + tex2D(_MainTex, uv - dy).r + tex2D(_MainTex, uv + dy).r;
                float diagonal = tex2D(_MainTex, uv - dx - dy).r + tex2D(_MainTex, uv + dx - dy).r
                               + tex2D(_MainTex, uv - dx + dy).r + tex2D(_MainTex, uv + dx + dy).r;
                float laplacian = (4.0f * cardinal + diagonal - 20.0f * hCurr) * (1.0f / 6.0f);

                float edgeDist = min(min(uv.x, 1.0f - uv.x), min(uv.y, 1.0f - uv.y));
                float sponge = lerp(saturate(edgeDist / 0.08f), 1.0f, saturate(_EdgeBounce));
                float damping = _WaveDamping * lerp(0.86f, 1.0f, sponge);

                float c2 = clamp(_WavePropagation, 0.01f, 0.42f);
                float hNext = (2.0f * hCurr - hPrev + c2 * laplacian) * damping;

                // Dynamic [loop] only executes for active interactors (usually 1) with soft target damping
                // so waves radiate outward freely instead of saturating into a static ring around the hull.
                [loop]
                for (int k = 0; k < _WoterWakeCount; k++)
                {
                    if (_WoterWakeParams[k].w > 0.5f)
                    {
                        float imp = EvaluateSweptWake(uv, _WoterWakeSegs[k], _WoterWakeParams[k]);
                        hNext += imp * (1.0f - saturate(abs(hCurr) * 0.65f));
                    }
                }

                hNext = clamp(hNext, -1.25f, 1.25f);
                return float4(hNext, hCurr, 0.0f, 1.0f);
            }
            ENDCG
        }

        // Pass 1: Derive Unified 4-Channel Dynamic LUT (RG=slopeXZ, B=height, A=analytical Laplacian caustic focus)
        Pass
        {
            Name "WOTER_DYNAMIC_DERIVE_LUT"

            CGPROGRAM
            #pragma vertex vertDerive
            #pragma fragment fragDerive
            #pragma target 3.0

            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _CausticFocusScale;
            float _SlopeScale;

            struct DeriveAppdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DeriveV2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DeriveV2f vertDerive(DeriveAppdata v)
            {
                DeriveV2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(DeriveV2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float4 fragDerive(DeriveV2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.uv;
                float2 dx = float2(_MainTex_TexelSize.x, 0.0f);
                float2 dy = float2(0.0f, _MainTex_TexelSize.y);

                float hC = tex2D(_MainTex, uv).r;
                float hL = tex2D(_MainTex, uv - dx).r;
                float hR = tex2D(_MainTex, uv + dx).r;
                float hD = tex2D(_MainTex, uv - dy).r;
                float hU = tex2D(_MainTex, uv + dy).r;

                float2 slopeXZ = float2(hR - hL, hU - hD) * (0.5f * _SlopeScale);
                float laplacian = (hL + hR + hD + hU) - 4.0f * hC;
                float causticMod = clamp(-laplacian * _CausticFocusScale, -0.55f, 2.50f);

                float edgeDist = min(min(uv.x, 1.0f - uv.x), min(uv.y, 1.0f - uv.y));
                float edgeMask = smoothstep(0.0f, 0.010f, edgeDist);
                return float4(slopeXZ * edgeMask, hC * edgeMask, causticMod * edgeMask);
            }
            ENDCG
        }
    }

    Fallback Off
}
