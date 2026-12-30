using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class DispersiveWavePhysicsTests
    {
        [Test]
        public void FastPadeTanh_MatchesExactTanhAndSmallArgumentLinearLimit()
        {
            Assert.AreEqual(0.0f, DispersiveWavePhysics.FastPadeTanh(0.0f), 1e-7f);
            Assert.AreEqual(0.02f, DispersiveWavePhysics.FastPadeTanh(0.02f), 1e-5f);
            Assert.AreEqual(1.0f, DispersiveWavePhysics.FastPadeTanh(3.7f), 1e-6f);
            Assert.AreEqual(-1.0f, DispersiveWavePhysics.FastPadeTanh(-4.5f), 1e-6f);

            for (int i = -50; i <= 50; i++)
            {
                float x = i * 0.1f;
                float exact = (float)System.Math.Tanh(x);
                float approx = DispersiveWavePhysics.FastPadeTanh(x);
                Assert.AreEqual(exact, approx, 0.002f);
            }
        }

        [Test]
        public void CapillaryGravityOmega_ExhibitsMinimumPhaseSpeedAt17mmCapillaryCrossover()
        {
            const float deepDepth = 5.0f;
            float kLongGravity = 2.0f * Mathf.PI / 1.50f;
            float kCrossover = 2.0f * Mathf.PI / 0.0173f;
            float kShortCapillary = 2.0f * Mathf.PI / 0.004f;

            float cpGravity = DispersiveWavePhysics.CapillaryGravityOmega(kLongGravity, deepDepth) / kLongGravity;
            float cpMin = DispersiveWavePhysics.CapillaryGravityOmega(kCrossover, deepDepth) / kCrossover;
            float cpCapillary = DispersiveWavePhysics.CapillaryGravityOmega(kShortCapillary, deepDepth) / kShortCapillary;

            Assert.Greater(cpGravity, cpMin * 4.0f, "Long gravity swells must travel faster than 1.7cm crossover waves.");
            Assert.Greater(cpCapillary, cpMin * 1.4f, "Short capillary ripples must speed up via surface tension k^3.");
            Assert.AreEqual(0.231f, cpMin, 0.015f, "Minimum air-water phase velocity must be ~23.1 cm/s.");
        }

        [Test]
        public void FastSinCosAndSmallAngleRotor_StayWithinTightErrorBounds()
        {
            for (int i = -50; i <= 50; i++)
            {
                float cycles = i * 0.037f;
                float rad = cycles * 2.0f * Mathf.PI;
                Vector2 approx = DispersiveWavePhysics.FastSinCosCycles(cycles);
                Assert.AreEqual(Mathf.Cos(rad), approx.x, 0.002f);
                Assert.AreEqual(Mathf.Sin(rad), approx.y, 0.002f);

                const float delta = 0.18f;
                Vector2 exactCosSin = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 perturbed = DispersiveWavePhysics.SmallAnglePerturbCosSin(exactCosSin, delta);
                Assert.AreEqual(Mathf.Cos(rad + delta), perturbed.x, 0.0012f);
                Assert.AreEqual(Mathf.Sin(rad + delta), perturbed.y, 0.0012f);
            }
        }

        [Test]
        public void StokesHarmonicsAndHessianCaustics_SharpenCrestsAndFocusLight()
        {
            Vector3 crest = DispersiveWavePhysics.EvaluateStokesHarmonicDerivatives(new Vector2(1.0f, 0.0f), 0.1f, 0.5f);
            Vector3 trough = DispersiveWavePhysics.EvaluateStokesHarmonicDerivatives(new Vector2(-1.0f, 0.0f), 0.1f, 0.5f);

            Assert.Greater(Mathf.Abs(crest.x), Mathf.Abs(trough.x), "Stokes harmonics must make crests taller/sharper than troughs.");
            Assert.Greater(Mathf.Abs(crest.z), Mathf.Abs(trough.z) * 3.0f, "Crest negative curvature must exceed trough curvature.");

            float cFlat = DispersiveWavePhysics.EvaluateHessianCausticIrradiance(Vector3.zero, 0.1f);
            float cCrest = DispersiveWavePhysics.EvaluateHessianCausticIrradiance(new Vector3(-9.5f, -9.5f, 0.0f), 0.1f);
            float cTrough = DispersiveWavePhysics.EvaluateHessianCausticIrradiance(new Vector3(5.0f, 5.0f, 0.0f), 0.1f);

            Assert.AreEqual(1.0f, cFlat, 0.03f);
            Assert.Greater(cCrest, 3.0f);
            Assert.Less(cTrough, 0.6f);
        }
    }
}
