using System.IO;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterReflectionTestHarnessTests
    {
        [Test]
        public void RunReflectionSuite_VerifiesProbesHybridAvatarFullMirrorAndTransparentSorting()
        {
            WoterPlanarMirrorSimulator.WithTempDirectory("woter-refl-nunit-", tempDir =>
            {
                ReflectionSuiteReport report = WoterReflectionTestHarness.RunReflectionSuite(tempDir, viewRes: 128);
                Assert.IsTrue(File.Exists(report.ContactSheetPath));
                Assert.IsTrue(File.Exists(Path.Combine(tempDir, "reflection_report.json")));

                float[] modeDeltas =
                {
                    report.ProbeVsNoProbeWorldDelta,
                    report.HybridVsProbesAvatarDelta,
                    report.FullMirrorWorldAndAvatarDelta,
                    report.TransparentGlassOverWaterDelta
                };
                float[] minExpected = { 0.003f, 0.003f, 0.006f, 0.008f };
                for (int i = 0; i < modeDeltas.Length; i++)
                {
                    Assert.Greater(modeDeltas[i], minExpected[i], $"Reflection verification metric #{i} fell below threshold.");
                }
            });
        }
    }
}
