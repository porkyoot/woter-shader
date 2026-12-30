using System.IO;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPatternProjectorTestHarnessTests
    {
        [Test]
        public void RunProjectorSuite_ProjectsAnimatedSunReactiveCausticsInDepthVolumeAndQuestOverlayModes()
        {
            string reportJsonPath = string.Empty;
            ProjectorSuiteReport report = null;

            WoterPlanarMirrorSimulator.WithTempDirectory("woter-proj-nunit-", tempDir =>
            {
                report = WoterPatternProjectorTestHarness.RunProjectorSuite(tempDir, viewRes: 128);
                reportJsonPath = Path.Combine(tempDir, "projector_report.json");
                Assert.IsTrue(File.Exists(report.ContactSheetPath), "Expected 2x2 indoor pool projector contact sheet.");
                Assert.IsTrue(File.Exists(reportJsonPath), "Expected JSON projector metrics report.");
            });

            Assert.IsNotNull(report);
            Assert.Greater(report.DepthVolumeVsBaselineDelta, 0.010f, "DepthVolume projector must illuminate walls and ceiling.");
            Assert.Greater(report.AnimatedEvolutionDelta, 0.006f, "Projected caustics must evolve with water LUT time.");
            Assert.Greater(report.SunAngleShiftDelta, 0.003f, "Sun rotation must shift reflected caustic angle.");
            Assert.Greater(report.SurfaceOverlayQuestDelta, 0.005f, "Quest SurfaceOverlay mode must work with DepthTextureMode.None.");
        }
    }
}
