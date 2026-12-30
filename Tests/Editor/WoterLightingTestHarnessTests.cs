using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterLightingTestHarnessTests
    {
        [Test]
        public void RunLightingSuite_ReactsToSunRotationAddedForwardAddSunAndBakedProbes()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "woter-light-nunit-" + Path.GetRandomFileName());
            try
            {
                List<RenderViewMetric> metrics = WoterLightingTestHarness.RunLightingSuite(tempDir, res: 128);
                Assert.AreEqual(5, metrics.Count);

                RenderViewMetric noon = metrics[0];
                RenderViewMetric sunset = metrics[1];
                RenderViewMetric night = metrics[2];
                RenderViewMetric addedSecondSun = metrics[3];
                RenderViewMetric pureBakedSh = metrics[4];

                Assert.Greater(noon.MeanLuminance, night.MeanLuminance * 2.2f,
                    "Lowering primary sun below horizon at night must dim water and reflections significantly.");
                Assert.Less(sunset.BlueToRedRatio, noon.BlueToRedRatio * 0.85f,
                    "Rotating and warming the sun to sunset must shift water reflections and caustics warmer.");
                Assert.Greater(addedSecondSun.MeanLuminance, night.MeanLuminance * 1.8f,
                    "Adding a 2nd realtime sun (ForwardAdd) must visibly illuminate ripples, glints, and caustics.");
                Assert.Greater(pureBakedSh.MeanLuminance, night.MeanLuminance * 1.4f,
                    "100% Baked Spherical Harmonics GI with zero realtime lights must illuminate water and caustics.");
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }

        [Test]
        public void RunLightingSuite_UnderwaterLookingUpReactsToPrimaryAndAddedSecondSun()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "woter-underlight-nunit-" + Path.GetRandomFileName());
            try
            {
                List<RenderViewMetric> metrics = WoterLightingTestHarness.RunLightingSuite(tempDir, res: 128, underwaterCamera: true);
                RenderViewMetric noon = metrics[0];
                RenderViewMetric sunset = metrics[1];
                RenderViewMetric night = metrics[2];
                RenderViewMetric addedSecondSun = metrics[3];

                Assert.Greater(noon.RimLuminance, night.RimLuminance * 2.0f,
                    "Underwater TIR canopy must dim significantly at night vs midday sun.");
                Assert.Less(sunset.BlueToRedRatio, noon.BlueToRedRatio * 0.90f,
                    "Rotating/warming sun to sunset must warm transmitted Snell's Window beam and TIR bounce.");
                Assert.Greater(addedSecondSun.MeanLuminance, night.MeanLuminance * 1.25f,
                    "Adding a 2nd realtime sun (ForwardAdd) must visibly illuminate underwater Snell's Window and TIR canopy.");
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
