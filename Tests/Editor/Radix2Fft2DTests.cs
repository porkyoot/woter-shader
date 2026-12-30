using System;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class Radix2Fft2DTests
    {
        [Test]
        public void ForwardThenInverse2D_RecoversOriginalSignalExactly()
        {
            const int n = 32;
            float[] origRe = new float[n * n];
            float[] origIm = new float[n * n];
            float[] workRe = new float[n * n];
            float[] workIm = new float[n * n];

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    float u = x / (float)n;
                    float v = y / (float)n;
                    origRe[idx] = Mathf.Cos(2.0f * Mathf.PI * (3.0f * u + 2.0f * v))
                                  + 0.5f * Mathf.Sin(2.0f * Mathf.PI * (5.0f * u - v));
                    origIm[idx] = 0.25f * Mathf.Cos(2.0f * Mathf.PI * (u + 4.0f * v));
                    workRe[idx] = origRe[idx];
                    workIm[idx] = origIm[idx];
                }
            }

            Radix2Fft2D.Forward2D(workRe, workIm, n);
            Radix2Fft2D.Inverse2D(workRe, workIm, n);

            for (int i = 0; i < origRe.Length; i++)
            {
                Assert.AreEqual(origRe[i], workRe[i], 1e-4f);
                Assert.AreEqual(origIm[i], workIm[i], 1e-4f);
            }
        }

        [Test]
        public void Inverse2D_RejectsNonPowerOfTwoOrMismatchedBuffers()
        {
            Assert.Throws<ArgumentException>(() => Radix2Fft2D.Inverse2D(new float[9], new float[9], 3));
            Assert.Throws<ArgumentNullException>(() => Radix2Fft2D.Inverse2D(null, new float[16], 4));
        }
    }
}
