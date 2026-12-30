using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterFineControlsUdonTests
    {
        [Test]
        public void CoreFineControls_MapPureWaterIorAndViscosityDefaultsWithoutPigUiDependency()
        {
            float iorNorm = Mathf.InverseLerp(1.00f, 2.00f, FluidOpticsAndViscosityMath.DefaultWaterIor);
            float viscNorm = Mathf.InverseLerp(0.20f, 4.00f, FluidOpticsAndViscosityMath.DefaultWaterViscosity);

            Assert.AreEqual(0.3333f, iorNorm, 1e-3f);
            Assert.AreEqual(0.2105f, viscNorm, 1e-3f);
            StringAssert.DoesNotContain("PigUi", WoterPigUiUdonBinder.FineControlsTypeName);
        }
    }
}
