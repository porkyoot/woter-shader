using System;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Pure deterministic 2D Radix-2 Cooley-Tukey Fast Fourier Transform for periodic wave synthesis.
    /// </summary>
    public static class Radix2Fft2D
    {
        public static void Inverse2D(float[] real, float[] imag, int size)
        {
            Transform2D(real, imag, size, inverse: true);
        }

        public static void Forward2D(float[] real, float[] imag, int size)
        {
            Transform2D(real, imag, size, inverse: false);
        }

        private static void Transform2D(float[] real, float[] imag, int size, bool inverse)
        {
            ValidateBuffers(real, imag, size);
            float[] lineRe = new float[size];
            float[] lineIm = new float[size];

            for (int y = 0; y < size; y++)
            {
                int offset = y * size;
                Array.Copy(real, offset, lineRe, 0, size);
                Array.Copy(imag, offset, lineIm, 0, size);
                Transform1D(lineRe, lineIm, size, inverse);
                Array.Copy(lineRe, 0, real, offset, size);
                Array.Copy(lineIm, 0, imag, offset, size);
            }

            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    int idx = y * size + x;
                    lineRe[y] = real[idx];
                    lineIm[y] = imag[idx];
                }

                Transform1D(lineRe, lineIm, size, inverse);
                for (int y = 0; y < size; y++)
                {
                    int idx = y * size + x;
                    real[idx] = lineRe[y];
                    imag[idx] = lineIm[y];
                }
            }
        }

        public static void Transform1D(float[] real, float[] imag, int n, bool inverse)
        {
            BitReversePermute(real, imag, n);
            float sign = inverse ? 1.0f : -1.0f;

            for (int len = 2; len <= n; len <<= 1)
            {
                int half = len >> 1;
                float angle = sign * (2.0f * Mathf.PI / len);
                Vector2 wStep = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                for (int start = 0; start < n; start += len)
                {
                    ButterflyBlock(real, imag, new Vector2Int(start, half), wStep);
                }
            }

            if (!inverse)
            {
                return;
            }

            float invN = 1.0f / n;
            for (int i = 0; i < n; i++)
            {
                real[i] *= invN;
                imag[i] *= invN;
            }
        }

        private static void ButterflyBlock(float[] real, float[] imag, Vector2Int span, Vector2 wStep)
        {
            int start = span.x;
            int half = span.y;
            float wRe = 1.0f;
            float wIm = 0.0f;
            for (int j = 0; j < half; j++)
            {
                int even = start + j;
                int odd = even + half;
                float tRe = wRe * real[odd] - wIm * imag[odd];
                float tIm = wRe * imag[odd] + wIm * real[odd];

                real[odd] = real[even] - tRe;
                imag[odd] = imag[even] - tIm;
                real[even] += tRe;
                imag[even] += tIm;

                float nextWRe = wRe * wStep.x - wIm * wStep.y;
                wIm = wRe * wStep.y + wIm * wStep.x;
                wRe = nextWRe;
            }
        }

        private static void BitReversePermute(float[] real, float[] imag, int n)
        {
            int j = 0;
            for (int i = 1; i < n; i++)
            {
                int bit = n >> 1;
                while ((j & bit) != 0)
                {
                    j ^= bit;
                    bit >>= 1;
                }

                j ^= bit;
                if (i < j)
                {
                    float tmpRe = real[i];
                    real[i] = real[j];
                    real[j] = tmpRe;

                    float tmpIm = imag[i];
                    imag[i] = imag[j];
                    imag[j] = tmpIm;
                }
            }
        }

        private static void ValidateBuffers(float[] real, float[] imag, int size)
        {
            if (real == null || imag == null)
            {
                throw new ArgumentNullException(real == null ? nameof(real) : nameof(imag));
            }

            if (size < 2 || (size & (size - 1)) != 0 || real.Length != size * size || imag.Length != size * size)
            {
                throw new ArgumentException("Buffers must match size*size where size is a power of two.");
            }
        }
    }
}
