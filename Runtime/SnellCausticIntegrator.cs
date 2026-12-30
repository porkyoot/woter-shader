using System;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Integrates underwater Snell-refracted light flux across a periodic water surface
    /// and packs surface slopes (R,G), height (B), and sqrt-encoded caustic irradiance (A) into RGBA32.
    /// </summary>
    public static class SnellCausticIntegrator
    {
        public const byte NeutralSlopeByte = 128;

        private readonly struct RayTraceContext
        {
            public readonly EulerianWaveGrid Wave;
            public readonly float[] Flux;
            public readonly float Depth;
            public readonly float Eta;
            public readonly float Weight;
            public readonly float SubStep;

            public RayTraceContext(EulerianWaveGrid wave, float[] flux, LutBakeSettings settings, int subSamples)
            {
                Wave = wave;
                Flux = flux;
                Depth = settings.CausticOpticalDepth;
                Eta = 1.0f / settings.WaterIor;
                Weight = 1.0f / (subSamples * subSamples);
                SubStep = 1.0f / (subSamples * wave.Size);
            }
        }

        public static float[] ComputeCausticIrradiance(EulerianWaveGrid wave, LutBakeSettings settings)
        {
            if (wave == null) throw new ArgumentNullException(nameof(wave));

            int n = wave.Size;
            float[] flux = new float[n * n];
            RayTraceContext ctx = new RayTraceContext(wave, flux, settings, subSamples: 2);

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    TraceTexelSubRays(in ctx, x, y);
                }
            }

            return SmoothPeriodic3x3(flux, n);
        }

        public static Vector3 RefractDownwardRay(float slopeX, float slopeZ, float eta)
        {
            Vector3 normal = new Vector3(-slopeX, 1.0f, -slopeZ).normalized;
            float cosI = normal.y;
            float sin2T = eta * eta * Mathf.Max(0.0f, 1.0f - cosI * cosI);
            float cosT = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - sin2T));
            float normalFactor = eta * cosI - cosT;
            return new Vector3(
                normalFactor * normal.x,
                -eta + normalFactor * normal.y,
                normalFactor * normal.z).normalized;
        }

        public static Color32[] PackLutPixels(EulerianWaveGrid wave, float[] caustics, LutBakeSettings settings)
        {
            if (wave == null) throw new ArgumentNullException(nameof(wave));
            if (caustics == null || caustics.Length != wave.Height.Length)
            {
                throw new ArgumentException("Caustic array length must match wave grid.");
            }

            int total = wave.Height.Length;
            Color32[] pixels = new Color32[total];
            float hSpan = Mathf.Max(wave.MaxHeight - wave.MinHeight, 1e-6f);
            bool flatHeight = (wave.MaxHeight - wave.MinHeight) < 1e-6f;

            for (int i = 0; i < total; i++)
            {
                byte r = EncodeSlopeByte(wave.SlopeX[i], settings.MaxEncodedSlope);
                byte g = EncodeSlopeByte(wave.SlopeZ[i], settings.MaxEncodedSlope);
                float hNorm = flatHeight ? 0.5f : (wave.Height[i] - wave.MinHeight) / hSpan;
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(hNorm * 255.0f), 0, 255);
                byte a = EncodeCausticByte(caustics[i], settings.MaxCausticIrradiance);
                pixels[i] = new Color32(r, g, b, a);
            }

            return pixels;
        }

        public static byte EncodeSlopeByte(float slope, float maxSlope)
        {
            float normalized = Mathf.Clamp(slope / Mathf.Max(maxSlope, 1e-5f), -1.0f, 1.0f);
            int encoded = NeutralSlopeByte + Mathf.RoundToInt(normalized * 127.0f);
            return (byte)Mathf.Clamp(encoded, 1, 255);
        }

        public static float DecodeSlopeByte(byte encoded, float maxSlope)
        {
            return ((encoded - NeutralSlopeByte) / 127.0f) * maxSlope;
        }

        public static byte EncodeCausticByte(float irradiance, float maxIrradiance)
        {
            float clamped = Mathf.Clamp(irradiance / Mathf.Max(maxIrradiance, 1e-5f), 0.0f, 1.0f);
            float perceptual = Mathf.Sqrt(clamped);
            return (byte)Mathf.Clamp(Mathf.RoundToInt(perceptual * 255.0f), 0, 255);
        }

        public static float DecodeCausticByte(byte encoded, float maxIrradiance)
        {
            float s = encoded / 255.0f;
            return s * s * maxIrradiance;
        }

        private static void TraceTexelSubRays(in RayTraceContext ctx, int cellX, int cellY)
        {
            int n = ctx.Wave.Size;
            float baseU = cellX / (float)n;
            float baseV = cellY / (float)n;

            for (int sy = 0; sy < 2; sy++)
            {
                float v = baseV + (sy + 0.25f) * ctx.SubStep;
                for (int sx = 0; sx < 2; sx++)
                {
                    float u = baseU + (sx + 0.25f) * ctx.SubStep;
                    float gx = GerstnerEulerianSampler.SampleBilinearPeriodic(ctx.Wave.SlopeX, n, u, v);
                    float gz = GerstnerEulerianSampler.SampleBilinearPeriodic(ctx.Wave.SlopeZ, n, u, v);
                    float h = GerstnerEulerianSampler.SampleBilinearPeriodic(ctx.Wave.Height, n, u, v);
                    Vector3 ray = RefractDownwardRay(gx, gz, ctx.Eta);
                    float travelDepth = Mathf.Max(0.01f, ctx.Depth + h);
                    float invAbsY = 1.0f / Mathf.Max(-ray.y, 0.1f);
                    Vector2 hitUv = new Vector2(
                        u + ray.x * invAbsY * travelDepth,
                        v + ray.z * invAbsY * travelDepth);
                    SplatBilinearPeriodic(ctx.Flux, n, hitUv, ctx.Weight);
                }
            }
        }

        private static void SplatBilinearPeriodic(float[] grid, int n, Vector2 uv, float weight)
        {
            float gx = (uv.x - Mathf.Floor(uv.x)) * n;
            float gy = (uv.y - Mathf.Floor(uv.y)) * n;
            int x0 = ((int)Mathf.Floor(gx)) & (n - 1);
            int y0 = ((int)Mathf.Floor(gy)) & (n - 1);
            int x1 = (x0 + 1) & (n - 1);
            int y1 = (y0 + 1) & (n - 1);
            float tx = gx - Mathf.Floor(gx);
            float ty = gy - Mathf.Floor(gy);

            grid[y0 * n + x0] += weight * (1.0f - tx) * (1.0f - ty);
            grid[y0 * n + x1] += weight * tx * (1.0f - ty);
            grid[y1 * n + x0] += weight * (1.0f - tx) * ty;
            grid[y1 * n + x1] += weight * tx * ty;
        }

        private static float[] SmoothPeriodic3x3(float[] src, int n)
        {
            float[] dst = new float[src.Length];
            for (int y = 0; y < n; y++)
            {
                int ym = (y - 1 + n) & (n - 1);
                int yp = (y + 1) & (n - 1);
                for (int x = 0; x < n; x++)
                {
                    int xm = (x - 1 + n) & (n - 1);
                    int xp = (x + 1) & (n - 1);
                    float center = src[y * n + x] * 0.36f;
                    float axial = (src[y * n + xm] + src[y * n + xp] + src[ym * n + x] + src[yp * n + x]) * 0.11f;
                    float diag = (src[ym * n + xm] + src[ym * n + xp] + src[yp * n + xm] + src[yp * n + xp]) * 0.05f;
                    dst[y * n + x] = center + axial + diag;
                }
            }

            return dst;
        }
    }
}
