using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Periodic Eulerian water surface height and analytic surface-gradient fields on [0, 1)^2.
    /// </summary>
    public sealed class EulerianWaveGrid
    {
        public int Size { get; }
        public float[] Height { get; }
        public float[] SlopeX { get; }
        public float[] SlopeZ { get; }
        public float MinHeight { get; }
        public float MaxHeight { get; }

        public EulerianWaveGrid(int size, float[] height, float[] slopeX, float[] slopeZ)
        {
            Size = size;
            Height = height;
            SlopeX = slopeX;
            SlopeZ = slopeZ;

            float minH = float.MaxValue;
            float maxH = float.MinValue;
            for (int i = 0; i < height.Length; i++)
            {
                if (height[i] < minH) minH = height[i];
                if (height[i] > maxH) maxH = height[i];
            }

            MinHeight = minH;
            MaxHeight = maxH;
        }
    }

    /// <summary>
    /// Evaluates Gerstner choppy trochoidal wave displacements via 2D IFFT and resamples onto
    /// a regular periodic Eulerian grid via contraction-mapping fixed-point inversion.
    /// </summary>
    public static class GerstnerEulerianSampler
    {
        private sealed class LagrangianFields
        {
            public int Size;
            public float[] Height;
            public float[] GradU;
            public float[] GradV;
            public float[] DispX;
            public float[] DispZ;
            public float[] JacUU;
            public float[] JacVV;
            public float[] JacUV;
            public float ChopScale;
        }

        public static EulerianWaveGrid SynthesizeEulerianGrid(LutBakeSettings settings)
        {
            ComplexSpectrum2D spectrum = PhillipsSpectrumGenerator.GenerateNormalized(settings);
            LagrangianFields lag = BuildLagrangianSheet(spectrum, settings.Choppiness);
            return ResampleToEulerian(lag);
        }

        public static float SampleBilinearPeriodic(float[] grid, int n, float u, float v)
        {
            float gx = (u - Mathf.Floor(u)) * n;
            float gy = (v - Mathf.Floor(v)) * n;
            int x0 = ((int)Mathf.Floor(gx)) & (n - 1);
            int y0 = ((int)Mathf.Floor(gy)) & (n - 1);
            int x1 = (x0 + 1) & (n - 1);
            int y1 = (y0 + 1) & (n - 1);
            float tx = gx - Mathf.Floor(gx);
            float ty = gy - Mathf.Floor(gy);

            float row0 = Mathf.Lerp(grid[y0 * n + x0], grid[y0 * n + x1], tx);
            float row1 = Mathf.Lerp(grid[y1 * n + x0], grid[y1 * n + x1], tx);
            return Mathf.Lerp(row0, row1, ty);
        }

        private static LagrangianFields BuildLagrangianSheet(ComplexSpectrum2D spec, float choppiness)
        {
            int n = spec.Size;
            int total = n * n;
            LagrangianFields f = new LagrangianFields
            {
                Size = n,
                Height = (float[])spec.Real.Clone(),
                GradU = PhillipsSpectrumGenerator.EvaluateSpatialDerivative(spec, xAxis: true),
                GradV = PhillipsSpectrumGenerator.EvaluateSpatialDerivative(spec, xAxis: false),
                DispX = new float[total],
                DispZ = new float[total],
                JacUU = new float[total],
                JacVV = new float[total],
                JacUV = new float[total]
            };

            float[] hImag = (float[])spec.Imag.Clone();
            Radix2Fft2D.Inverse2D(f.Height, hImag, n);
            PopulateChoppyFields(spec, f);
            f.ChopScale = ComputeSafeChopScale(choppiness, f);
            return f;
        }

        private static void PopulateChoppyFields(ComplexSpectrum2D spec, LagrangianFields f)
        {
            int n = spec.Size;
            int total = n * n;
            float[] dxIm = new float[total];
            float[] dzIm = new float[total];
            float[] juuIm = new float[total];
            float[] jvvIm = new float[total];
            float[] juvIm = new float[total];

            for (int y = 0; y < n; y++)
            {
                float kz = 2.0f * Mathf.PI * PhillipsSpectrumGenerator.SignedFreq(y, n);
                for (int x = 0; x < n; x++)
                {
                    float kx = 2.0f * Mathf.PI * PhillipsSpectrumGenerator.SignedFreq(x, n);
                    float k = Mathf.Sqrt(kx * kx + kz * kz);
                    if (k < 1e-6f) continue;

                    int idx = y * n + x;
                    float invK = 1.0f / k;
                    f.DispX[idx] = -(kx * invK) * spec.Imag[idx];
                    dxIm[idx] = (kx * invK) * spec.Real[idx];
                    f.DispZ[idx] = -(kz * invK) * spec.Imag[idx];
                    dzIm[idx] = (kz * invK) * spec.Real[idx];

                    f.JacUU[idx] = -(kx * kx * invK) * spec.Real[idx];
                    juuIm[idx] = -(kx * kx * invK) * spec.Imag[idx];
                    f.JacVV[idx] = -(kz * kz * invK) * spec.Real[idx];
                    jvvIm[idx] = -(kz * kz * invK) * spec.Imag[idx];
                    f.JacUV[idx] = -(kx * kz * invK) * spec.Real[idx];
                    juvIm[idx] = -(kx * kz * invK) * spec.Imag[idx];
                }
            }

            Radix2Fft2D.Inverse2D(f.DispX, dxIm, n);
            Radix2Fft2D.Inverse2D(f.DispZ, dzIm, n);
            Radix2Fft2D.Inverse2D(f.JacUU, juuIm, n);
            Radix2Fft2D.Inverse2D(f.JacVV, jvvIm, n);
            Radix2Fft2D.Inverse2D(f.JacUV, juvIm, n);
        }

        private static float ComputeSafeChopScale(float desiredChop, LagrangianFields f)
        {
            if (desiredChop <= 1e-5f) return 0.0f;
            float scale = desiredChop;
            for (int iter = 0; iter < 8; iter++)
            {
                if (MinJacobianDeterminant(scale, f) >= 0.32f) break;
                scale *= 0.82f;
            }

            return scale;
        }

        private static float MinJacobianDeterminant(float scale, LagrangianFields f)
        {
            float minDet = 1.0f;
            for (int i = 0; i < f.JacUU.Length; i++)
            {
                float det = (1.0f + scale * f.JacUU[i]) * (1.0f + scale * f.JacVV[i])
                            - (scale * f.JacUV[i]) * (scale * f.JacUV[i]);
                if (det < minDet) minDet = det;
            }

            return minDet;
        }

        private static EulerianWaveGrid ResampleToEulerian(LagrangianFields f)
        {
            int n = f.Size;
            int total = n * n;
            float[] height = new float[total];
            float[] slopeX = new float[total];
            float[] slopeZ = new float[total];
            float invN = 1.0f / n;

            for (int y = 0; y < n; y++)
            {
                float z = y * invN;
                for (int x = 0; x < n; x++)
                {
                    Vector2 uv = InvertLagrangianPoint(f, x * invN, z);
                    int idx = y * n + x;
                    height[idx] = SampleBilinearPeriodic(f.Height, n, uv.x, uv.y);
                    Vector2 slope = EvaluateEulerianSlope(f, uv.x, uv.y);
                    slopeX[idx] = slope.x;
                    slopeZ[idx] = slope.y;
                }
            }

            return new EulerianWaveGrid(n, height, slopeX, slopeZ);
        }

        private static Vector2 InvertLagrangianPoint(LagrangianFields f, float x, float z)
        {
            float u = x;
            float v = z;
            for (int k = 0; k < 6; k++)
            {
                u = x - f.ChopScale * SampleBilinearPeriodic(f.DispX, f.Size, u, v);
                v = z - f.ChopScale * SampleBilinearPeriodic(f.DispZ, f.Size, u, v);
            }

            return new Vector2(u, v);
        }

        private static Vector2 EvaluateEulerianSlope(LagrangianFields f, float u, float v)
        {
            int n = f.Size;
            float gu = SampleBilinearPeriodic(f.GradU, n, u, v);
            float gv = SampleBilinearPeriodic(f.GradV, n, u, v);
            float j11 = 1.0f + f.ChopScale * SampleBilinearPeriodic(f.JacUU, n, u, v);
            float j22 = 1.0f + f.ChopScale * SampleBilinearPeriodic(f.JacVV, n, u, v);
            float j12 = f.ChopScale * SampleBilinearPeriodic(f.JacUV, n, u, v);
            float invDet = 1.0f / Mathf.Max(j11 * j22 - j12 * j12, 0.05f);
            return new Vector2((j22 * gu - j12 * gv) * invDet, (-j12 * gu + j11 * gv) * invDet);
        }
    }
}
