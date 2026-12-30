using System.IO;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDynamicAnimationHarnessTests
    {
        [Test]
        public void RunAnimationSuite_EvolvesDispersiveWavesWithDepthPhysicsAndStableEnergy()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "woter-dyn-nunit-" + Path.GetRandomFileName());
            try
            {
                DynamicAnimationReport report = WoterDynamicAnimationHarness.RunAnimationSuite(tempDir, viewRes: 128);
                Assert.IsTrue(File.Exists(report.TimelapseSheetPath));

                Assert.Greater(report.MeanFrameDelta, 0.010f,
                    "Dispersive wave advection and orbital domain warp must visibly animate ripples, glints, and caustics.");
                Assert.Less(report.MaxLuminanceDrift, 0.025f,
                    "Wave animation must conserve overall scene luminance without temporal flicker.");
                Assert.Greater(report.ShallowVsDeepDelta, 0.004f,
                    "Pade tanh(k*H) finite-depth dispersion must alter wave phase velocities between shallow and deep basins.");
                Assert.AreEqual(0.0f, report.DisabledAnimationDelta, 1e-6f,
                    "Disabling optional animation (_WOTER_ANIMATION_ON off) must produce a 100% static zero-drift render.");
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
