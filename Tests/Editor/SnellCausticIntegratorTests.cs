using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class SnellCausticIntegratorTests
    {
        [Test]
        public void SlopeEncoding_MapsZeroSlopeToExactByte128AndRoundtrips()
        {
            byte zeroByte = SnellCausticIntegrator.EncodeSlopeByte(0.0f, 0.45f);
            Assert.AreEqual(SnellCausticIntegrator.NeutralSlopeByte, zeroByte);
            Assert.AreEqual(0.0f, SnellCausticIntegrator.DecodeSlopeByte(zeroByte, 0.45f));

            byte pos = SnellCausticIntegrator.EncodeSlopeByte(0.225f, 0.45f);
            Assert.AreEqual(0.225f, SnellCausticIntegrator.DecodeSlopeByte(pos, 0.45f), 0.005f);
        }

        [Test]
        public void RefractDownwardRay_ObeysSnellsLawAngleIdentity()
        {
            const float ior = 1.3333f;
            const float eta = 1.0f / ior;
            const float slopeX = 0.35f;

            Vector3 normal = new Vector3(-slopeX, 1.0f, 0.0f).normalized;
            Vector3 incident = Vector3.down;
            Vector3 refracted = SnellCausticIntegrator.RefractDownwardRay(slopeX, 0.0f, eta);

            float sinThetaI = Vector3.Cross(incident, normal).magnitude;
            float sinThetaT = Vector3.Cross(refracted, -normal).magnitude;
            Assert.AreEqual(sinThetaI, ior * sinThetaT, 1e-4f);
        }

        [Test]
        public void ComputeCausticIrradiance_ConservesTotalLuminousFluxAndFocusesCrests()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(64, 133742);
            EulerianWaveGrid wave = GerstnerEulerianSampler.SynthesizeEulerianGrid(cfg);
            float[] caustics = SnellCausticIntegrator.ComputeCausticIrradiance(wave, cfg);

            double sum = 0.0;
            float maxC = 0.0f;
            float minC = float.MaxValue;
            for (int i = 0; i < caustics.Length; i++)
            {
                sum += caustics[i];
                if (caustics[i] > maxC) maxC = caustics[i];
                if (caustics[i] < minC) minC = caustics[i];
            }

            float meanIrradiance = (float)(sum / caustics.Length);
            Assert.AreEqual(1.0f, meanIrradiance, 1e-3f, "Snell ray splatting must conserve luminous flux.");
            Assert.Greater(maxC, 1.75f, "Convex wave crests must focus bright caustic filaments.");
            Assert.Less(minC, 0.65f, "Concave wave troughs must diverge rays into darker basins.");
        }
    }
}
