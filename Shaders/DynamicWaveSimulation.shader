Shader "Hidden/WoterShoder/DynamicWaveSimulation"
{
    Properties
    {
        _MainTex ("Unified Wave State & LUT (R=dh/dx, G=dh/dz, B=hCurr, A=hPrev)", 2D) = "black" {}
        _WavePropagation ("CFL-Clamped Propagation c^2", Range(0.01, 0.42)) = 0.28
        _WaveDamping ("Viscous Attenuation Damping", Range(0.85, 0.997)) = 0.990
        _EdgeBounce ("Mesh Edge Reflection (0=Absorb, 1=Bounce)", Range(0.0, 1.0)) = 1.0
        _SlopeScale ("Dynamic LUT Slope Scale", Range(0.1, 8.0)) = 2.80
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        // Single-Pass 5-Tap Verlet 2D Wave Step + Direct Unified LUT Output (50% fewer blits, 64% fewer taps!)
        // Channel Layout (ARGBHalf, Bilinear, Clamp):
        //   R : dh/dx world slope (edge-feathered for 1-tap consumer shaders)
        //   G : dh/dz world slope (edge-feathered for 1-tap consumer shaders)
        //   B : hNext current wave height (feeds next step & consumer shaders directly)
        //   A : hCurr previous wave height (Verlet history)
        Pass
        {
            Name "WOTER_DYNAMIC_WAVE_SINGLE_PASS"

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
            float _SlopeScale;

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

            inline float FastBell(float d2)
            {
                float inv = rcp(1.0f + d2);
                return inv * inv;
            }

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

                float trough = -FastBell(d2 * 1.45f) * saturate(1.0f - d2 * 0.08f);
                float impulse = trough * prm.y;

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

                // 5-tap stencil simultaneously drives BOTH Verlet wave propagation AND consumer LUT slopes!
                float2 stateC = tex2D(_MainTex, uv).ba;
                float hCurr = stateC.x;
                float hPrev = stateC.y;

                float hL = tex2D(_MainTex, uv - dx).b;
                float hR = tex2D(_MainTex, uv + dx).b;
                float hD = tex2D(_MainTex, uv - dy).b;
                float hU = tex2D(_MainTex, uv + dy).b;

                float laplacian = (hL + hR + hD + hU) - 4.0f * hCurr;
                float edgeDist = min(min(uv.x, 1.0f - uv.x), min(uv.y, 1.0f - uv.y));
                float sponge = lerp(saturate(edgeDist / 0.08f), 1.0f, saturate(_EdgeBounce));
                float damping = _WaveDamping * lerp(0.86f, 1.0f, sponge);

                float c2 = clamp(_WavePropagation, 0.01f, 0.42f);
                float hNext = (2.0f * hCurr - hPrev + c2 * laplacian) * damping;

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
                float edgeMask = smoothstep(0.0f, 0.010f, edgeDist);
                float2 slopeXZ = float2(hR - hL, hU - hD) * (0.5f * _SlopeScale * edgeMask);

                return float4(slopeXZ.x, slopeXZ.y, hNext, hCurr);
            }
            ENDCG
        }
    }

    Fallback Off
}
