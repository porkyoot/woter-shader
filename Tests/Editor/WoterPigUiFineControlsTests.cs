using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPigUiFineControlsTests
    {
        [Test]
        public void FineSliderRanges_MapPureWaterDefaultsIntoCleanNormalizedSliderPositions()
        {
            float iorSliderVal = Mathf.InverseLerp(1.00f, 2.00f, FluidOpticsAndViscosityMath.DefaultWaterIor);
            float viscSliderVal = Mathf.InverseLerp(0.20f, 4.00f, FluidOpticsAndViscosityMath.DefaultWaterViscosity);

            Assert.AreEqual(0.3333f, iorSliderVal, 1e-3f);
            Assert.AreEqual(0.2105f, viscSliderVal, 1e-3f);
            StringAssert.Contains("WoterPigUiFineControls", WoterPigUiUdonBinder.FineControlsTypeName);
        }
    }
}
