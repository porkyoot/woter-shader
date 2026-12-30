using System.IO;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterReflectionTestHarnessTests
    {
        [Test]
        public void RunReflectionSuite_VerifiesProbesFullMirrorAndTransparentSorting()
        {
            WoterPlanarMirrorSimulator.WithTempDirectory("woter-refl-nunit-", tempDir =>
            {
                ReflectionSuiteReport report = WoterReflectionTestHarness.RunReflectionSuite(tempDir, viewRes: 128);
                Assert.IsTrue(File.Exists(report.ContactSheetPath));
                Assert.IsTrue(File.Exists(Path.Combine(tempDir, "reflection_report.json")));

                Assert.Greater(report.ProbeVsNoProbeWorldDelta, 0.003f, "Probes mode must reflect probe environment.");
                Assert.Greater(report.FullMirrorWorldAndAvatarDelta, 0.006f, "FullMirror mode must reflect world & avatar.");
                Assert.Greater(report.TransparentGlassOverWaterDelta, 0.008f, "Transparent glass must sort cleanly over water.");
            });
        }
    }
}
