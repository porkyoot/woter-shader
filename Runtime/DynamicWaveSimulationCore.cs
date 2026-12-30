using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Pure deterministic functional core for dynamic water displacement:
    /// world-to-domain UV packing, swept-capsule leading bow-wave impulse,
    /// isotropic 9-tap Neumann-reflective wave stepping, and artificial auto-sleep fade curves.
    /// </summary>
    public static class DynamicWaveSimulationCore
    {
        public const float MaxStablePropagationSq = 0.42f;
        public const float DefaultNoiseGateLow = 0.0003f;
        public const float DefaultNoiseGateHigh = 0.0025f;

        /// <summary>
        /// Packs world XZ pool bounds into shader uniform (minX, minZ, invSizeX, invSizeZ).
        /// </summary>
        public static Vector4 PackPoolBounds(Vector2 centerXz, Vector2 sizeXz)
        {
            float sx = Mathf.Max(sizeXz.x, 0.25f);
            float sz = Mathf.Max(sizeXz.y, 0.25f);
            float minX = centerXz.x - sx * 0.5f;
            float minZ = centerXz.y - sz * 0.5f;
            return new Vector4(minX, minZ, 1.0f / sx, 1.0f / sz);
        }

        public static Vector2 WorldXzToPoolUv(Vector2 worldXz, Vector4 packedBounds)
        {
            return new Vector2(
                (worldXz.x - packedBounds.x) * packedBounds.z,
                (worldXz.y - packedBounds.y) * packedBounds.w);
        }

        public static bool IsSegmentInsidePool(SweptWakeSegment seg, float marginUv = 0.08f)
        {
            float minBound = -marginUv;
            float maxBound = 1.0f + marginUv;
            bool prevIn = seg.PrevUv.x >= minBound && seg.PrevUv.x <= maxBound
                       && seg.PrevUv.y >= minBound && seg.PrevUv.y <= maxBound;
            bool currIn = seg.CurrUv.x >= minBound && seg.CurrUv.x <= maxBound
                       && seg.CurrUv.y >= minBound && seg.CurrUv.y <= maxBound;
            return prevIn || currIn;
        }

        /// <summary>
        /// Evaluates the continuous swept-capsule dipole impulse (connected wake trough + shoulder crests
        /// + forward-projected leading bow wave crest) at a normalized domain UV.
        /// Mirrors WoterDynamicWaveSim.shader exactly for 1:1 CPU/GPU parity.
        /// </summary>
        public static float EvaluateSweptWakeImpulse(Vector2 uv, SweptWakeSegment seg)
        {
            float radius = Mathf.Max(seg.RadiusUv, 0.005f);
            float invR = 1.0f / radius;

            Vector2 ab = seg.CurrUv - seg.PrevUv;
            float segLenSq = ab.sqrMagnitude;
            float segLen = Mathf.Sqrt(segLenSq);

            float t = segLenSq > 1e-10f
                ? Mathf.Clamp01(Vector2.Dot(uv - seg.PrevUv, ab) / segLenSq)
                : 1.0f;
            Vector2 closest = seg.PrevUv + ab * t;
            Vector2 diff = (uv - closest) * invR;
            float d2 = diff.sqrMagnitude;

            float invTrough = 1.0f / (1.0f + d2 * 1.45f);
            float trough = -(invTrough * invTrough) * Mathf.Clamp01(1.0f - d2 * 0.08f);
            float impulse = trough * seg.Strength;

            if (segLen > 1e-5f && seg.BowBias > 1e-4f)
            {
                Vector2 fwd = ab / segLen;
                Vector2 right = new Vector2(-fwd.y, fwd.x);
                Vector2 relNose = (uv - seg.CurrUv) * invR;
                float fwdCoord = Vector2.Dot(relNose, fwd) - 0.85f;
                float latCoord = Vector2.Dot(relNose, right) * 0.68f;
                float bowD2 = fwdCoord * fwdCoord * 1.35f + latCoord * latCoord * 1.15f;
                float invBow = 1.0f / (1.0f + bowD2);
                float bowCrest = (invBow * invBow) * Mathf.Clamp01(1.0f - bowD2 * 0.09f);
                float speedScale = Mathf.Clamp01(segLen * invR * 1.35f + 0.25f);
                impulse += bowCrest * seg.Strength * seg.BowBias * speedScale;
            }

            return Mathf.Clamp(impulse, -1.0f, 1.0f);
        }

        /// <summary>
        /// Computes smooth artificial fade-out multiplier in [0, 1] as idle time approaches AutoSleepSeconds.
        /// Returns 0.0 when the simulation should stop GPU blits completely (0.00 ms idle cost).
        /// </summary>
        public static float ComputeArtificialFadeFactor(float idleSeconds, DynamicWaveParams cfg)
        {
            DynamicWaveParams p = cfg.Clamped();
            if (idleSeconds <= 0.0f) return 1.0f;
            if (idleSeconds >= p.AutoSleepSeconds) return 0.0f;

            float fadeStart = p.AutoSleepSeconds - p.ArtificialFadeSeconds;
            if (idleSeconds <= fadeStart) return 1.0f;

            float u = Mathf.Clamp01((idleSeconds - fadeStart) / p.ArtificialFadeSeconds);
            float smooth = u * u * (3.0f - 2.0f * u);
            return 1.0f - smooth;
        }

        /// <summary>
        /// Advances a small CPU reference grid by one isotropic 9-tap wave step with Neumann rigid-wall
        /// boundary reflection (dh/dn = 0 when EdgeBounce == 1) or border sponge damping (EdgeBounce == 0).
        /// </summary>
        public static void StepReferenceGrid(ReferenceWaveGrid grid, DynamicWaveParams cfg)
        {
            DynamicWaveParams p = cfg.Clamped();
            int n = grid.Size;
            float invSize = 1.0f / n;

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float lap = SampleIsotropicLaplacian(grid.Curr, n, x, y);
                    float edgeDist = Mathf.Min(
                        Mathf.Min((x + 0.5f) * invSize, 1.0f - (x + 0.5f) * invSize),
                        Mathf.Min((y + 0.5f) * invSize, 1.0f - (y + 0.5f) * invSize));
                    float sponge = Mathf.Lerp(Mathf.Clamp01(edgeDist / 0.08f), 1.0f, p.EdgeBounce);
                    float effDamping = FluidOpticsAndViscosityMath.ComputeViscousWakeDamping(p.Damping, p.Viscosity);
                    float damping = effDamping * Mathf.Lerp(0.86f, 1.0f, sponge);

                    float hNext = (2.0f * grid.Curr[idx] - grid.Prev[idx] + p.PropagationSpeedSq * lap) * damping;
                    grid.Next[idx] = Mathf.Clamp(hNext, -1.25f, 1.25f);
                }
            }

            grid.SwapAfterStep();
        }

        private static float SampleIsotropicLaplacian(float[] grid, int n, int x, int y)
        {
            int xm = x > 0 ? x - 1 : 0;
            int xp = x < n - 1 ? x + 1 : n - 1;
            int ym = y > 0 ? y - 1 : 0;
            int yp = y < n - 1 ? y + 1 : n - 1;

            float c = grid[y * n + x];
            float cardinal = grid[y * n + xm] + grid[y * n + xp] + grid[ym * n + x] + grid[yp * n + x];
            float diagonal = grid[ym * n + xm] + grid[ym * n + xp] + grid[yp * n + xm] + grid[yp * n + xp];
            return (4.0f * cardinal + diagonal - 20.0f * c) * (1.0f / 6.0f);
        }
    }
}
