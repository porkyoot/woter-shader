using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class PhillipsSpectrumGeneratorTests
    {
        [Test]
        public void GenerateNormalized_EnforcesHermitianSymmetryAndZeroImaginarySpatialField()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(64, 99);
            ComplexSpectrum2D spec = PhillipsSpectrumGenerator.GenerateNormalized(cfg);

            Assert.AreEqual(0.0f, spec.Real[0], 1e-6f);
            Assert.AreEqual(0.0f, spec.Imag[0], 1e-6f);

            float[] spatialRe = (float[])spec.Real.Clone();
            float[] spatialIm = (float[])spec.Imag.Clone();
            Radix2Fft2D.Inverse2D(spatialRe, spatialIm, spec.Size);

            float maxImag = 0.0f;
            for (int i = 0; i < spatialIm.Length; i++)
            {
                float absIm = Mathf.Abs(spatialIm[i]);
                if (absIm > maxImag) maxImag = absIm;
            }

            Assert.Less(maxImag, 1e-5f, "Hermitian spectrum must invert to a purely real height field.");
        }

        [Test]
        public void EvaluateSpatialDerivative_MatchesTarget99thPercentileSlope()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(64, 4242);
            ComplexSpectrum2D spec = PhillipsSpectrumGenerator.GenerateNormalized(cfg);
            float[] gx = PhillipsSpectrumGenerator.EvaluateSpatialDerivative(spec, xAxis: true);
            float[] gz = PhillipsSpectrumGenerator.EvaluateSpatialDerivative(spec, xAxis: false);

            float[] mags = new float[gx.Length];
            for (int i = 0; i < gx.Length; i++)
            {
                mags[i] = Mathf.Sqrt(gx[i] * gx[i] + gz[i] * gz[i]);
            }

            System.Array.Sort(mags);
            float p99 = mags[(int)(mags.Length * 0.99f)];
            Assert.AreEqual(cfg.TargetPeakSlope, p99, 0.01f);
        }
    }
}
