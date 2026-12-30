using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class FluidOpticsAndViscosityMathTests
    {
        [Test]
        public void PureWaterDefaults_ProduceExactIdentityMultipliers()
        {
            float ior = FluidOpticsAndViscosityMath.DefaultWaterIor;
            float visc = FluidOpticsAndViscosityMath.DefaultWaterViscosity;

            Assert.AreEqual(1.3333f, ior, 1e-4f);
            Assert.AreEqual(1.00f, visc, 1e-4f);
            Assert.AreEqual(1.0f, FluidOpticsAndViscosityMath.ComputeViscousChopWeight(visc), 1e-4f);
            Assert.AreEqual(1.25f, FluidOpticsAndViscosityMath.ComputeViscousWaveSpeed(1.25f, visc), 1e-4f);
            Assert.AreEqual(0.075f, FluidOpticsAndViscosityMath.ComputeViscousMicroRoughness(0.075f, visc), 1e-5f);
            Assert.AreEqual(0.990f, FluidOpticsAndViscosityMath.ComputeViscousWakeDamping(0.990f, visc), 1e-5f);
            Assert.AreEqual(1.0f, FluidOpticsAndViscosityMath.ComputeIorCausticGain(ior), 1e-3f);
            Assert.AreEqual(1.0f, FluidOpticsAndViscosityMath.ComputeIorBounceGain(ior), 1e-3f);
        }

        [Test]
        public void ViscosityAndRefractionExtremes_BehaveMonotonicallyAndPhysically()
        {
            float thinChop = FluidOpticsAndViscosityMath.ComputeViscousChopWeight(0.35f);
            float waterChop = FluidOpticsAndViscosityMath.ComputeViscousChopWeight(1.00f);
            float syrupChop = FluidOpticsAndViscosityMath.ComputeViscousChopWeight(4.00f);
            Assert.Greater(thinChop, waterChop);
            Assert.Less(syrupChop, waterChop);

            float waterDamping = FluidOpticsAndViscosityMath.ComputeViscousWakeDamping(0.990f, 1.00f);
            float honeyDamping = FluidOpticsAndViscosityMath.ComputeViscousWakeDamping(0.990f, 4.50f);
            Assert.Less(honeyDamping, waterDamping);

            Assert.AreEqual(0.0f, FluidOpticsAndViscosityMath.ComputeIorCausticGain(1.00f), 1e-3f);
            Assert.AreEqual(0.0f, FluidOpticsAndViscosityMath.ComputeIorBounceGain(1.00f), 1e-3f);
            Assert.Greater(FluidOpticsAndViscosityMath.ComputeIorCausticGain(1.55f), 1.0f);
            Assert.Greater(FluidOpticsAndViscosityMath.ComputeIorBounceGain(1.55f), 1.0f);
        }
    }
}
