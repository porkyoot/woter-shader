using System;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Complex 2D frequency-domain wave spectrum grid on an N x N periodic lattice.
    /// </summary>
    public sealed class ComplexSpectrum2D
    {
        public int Size { get; }
        public float[] Real { get; }
        public float[] Imag { get; }

        public ComplexSpectrum2D(int size, float[] real, float[] imag)
        {
            Size = size;
            Real = real;
            Imag = imag;
        }
    }

    /// <summary>
    /// Generates a deterministic Hermitian-symmetric 2D Phillips-capillary directional ocean wave spectrum.
    /// </summary>
    public static class PhillipsSpectrumGenerator
    {
        public static ComplexSpectrum2D GenerateNormalized(LutBakeSettings settings)
        {
            ComplexSpectrum2D spectrum = BuildHermitianSpectrum(settings);
            NormalizeToTargetSlope(spectrum, settings.TargetPeakSlope);
            return spectrum;
        }

        public static float[] EvaluateSpatialDerivative(ComplexSpectrum2D spectrum, bool xAxis)
        {
            int n = spectrum.Size;
            int total = n * n;
            float[] gradRe = new float[total];
            float[] gradIm = new float[total];

            for (int y = 0; y < n; y++)
            {
                float kz = 2.0f * Mathf.PI * SignedFreq(y, n);
                for (int x = 0; x < n; x++)
                {
                    float k = xAxis ? 2.0f * Mathf.PI * SignedFreq(x, n) : kz;
                    int idx = y * n + x;
                    gradRe[idx] = -k * spectrum.Imag[idx];
                    gradIm[idx] = k * spectrum.Real[idx];
                }
            }

            Radix2Fft2D.Inverse2D(gradRe, gradIm, n);
            return gradRe;
        }

        public static int SignedFreq(int index, int n) => index < (n >> 1) ? index : index - n;

        private static ComplexSpectrum2D BuildHermitianSpectrum(LutBakeSettings settings)
        {
            int n = settings.Resolution;
            int total = n * n;
            float[] rawRe = new float[total];
            float[] rawIm = new float[total];
            uint rng = (uint)settings.Seed ^ 0x9E3779B9u;
            Vector2 windDir = new Vector2(Mathf.Cos(settings.WindAngleRadians), Mathf.Sin(settings.WindAngleRadians));

            int half = n >> 1;
            for (int my = -half + 1; my < half; my++)
            {
                for (int mx = -half + 1; mx < half; mx++)
                {
                    if (mx == 0 && my == 0) continue;
                    float amp = Mathf.Sqrt(EvaluateModePower(new Vector2Int(mx, my), settings, windDir));
                    Vector2 gauss = NextGaussianPair(ref rng);
                    int idx = ((my + n) & (n - 1)) * n + ((mx + n) & (n - 1));
                    rawRe[idx] = gauss.x * amp;
                    rawIm[idx] = gauss.y * amp;
                }
            }

            return Symmetrize(n, rawRe, rawIm);
        }

        private static ComplexSpectrum2D Symmetrize(int n, float[] rawRe, float[] rawIm)
        {
            int total = n * n;
            float[] hRe = new float[total];
            float[] hIm = new float[total];
            const float invSqrt2 = 0.70710678f;

            for (int y = 0; y < n; y++)
            {
                int ny = (n - y) & (n - 1);
                for (int x = 0; x < n; x++)
                {
                    int nx = (n - x) & (n - 1);
                    int idx = y * n + x;
                    int sym = ny * n + nx;
                    hRe[idx] = (rawRe[idx] + rawRe[sym]) * invSqrt2;
                    hIm[idx] = (rawIm[idx] - rawIm[sym]) * invSqrt2;
                }
            }

            return new ComplexSpectrum2D(n, hRe, hIm);
        }

        private static float EvaluateModePower(Vector2Int mode, LutBakeSettings cfg, Vector2 windDir)
        {
            float m2 = mode.x * mode.x + mode.y * mode.y;
            float m = Mathf.Sqrt(m2);
            float kp = cfg.PeakWaveCycles;
            float kc = cfg.CapillaryCutoffCycles;

            float lowCut = Mathf.Exp(-(kp * kp) / m2);
            float highCut = Mathf.Exp(-m2 / (kc * kc));
            float phillips = (lowCut * highCut) / (m2 * m2);

            float align = (mode.x * windDir.x + mode.y * windDir.y) / m;
            float directional = (1.0f - cfg.WindAnisotropy) + cfg.WindAnisotropy * (align * align);
            return phillips * directional;
        }

        private static void NormalizeToTargetSlope(ComplexSpectrum2D spectrum, float targetSlope)
        {
            float[] gx = EvaluateSpatialDerivative(spectrum, xAxis: true);
            float[] gz = EvaluateSpatialDerivative(spectrum, xAxis: false);
            float[] mags = new float[gx.Length];
            for (int i = 0; i < gx.Length; i++)
            {
                mags[i] = Mathf.Sqrt(gx[i] * gx[i] + gz[i] * gz[i]);
            }

            Array.Sort(mags);
            int p99Index = Mathf.Clamp((int)(mags.Length * 0.99f), 0, mags.Length - 1);
            float scale = targetSlope / Mathf.Max(mags[p99Index], 1e-6f);
            for (int i = 0; i < spectrum.Real.Length; i++)
            {
                spectrum.Real[i] *= scale;
                spectrum.Imag[i] *= scale;
            }
        }

        private static Vector2 NextGaussianPair(ref uint state)
        {
            float u1 = Mathf.Max(NextUnitFloat(ref state), 1e-6f);
            float u2 = NextUnitFloat(ref state);
            float r = Mathf.Sqrt(-2.0f * Mathf.Log(u1));
            float theta = 2.0f * Mathf.PI * u2;
            return new Vector2(r * Mathf.Cos(theta), r * Mathf.Sin(theta));
        }

        private static float NextUnitFloat(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777216.0f;
        }
    }
}
