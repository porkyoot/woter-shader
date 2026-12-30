using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterFarReflectionTestHarnessTests
    {
        [Test]
        public void RunFarAlignmentSuite_EliminatesOpenWaterProbeGhostsAndAlignsPlanarMirrorFarFromOrigin()
        {
            string outDir = Path.Combine(Path.GetTempPath(), "woter-far-reflection-test");
            FarReflectionAlignmentReport report = WoterFarReflectionTestHarness.RunFarAlignmentSuite(outDir, res: 320);

            Assert.IsTrue(File.Exists(report.ContactSheetPath), "2x2 far-reflection alignment sheet must exist.");
            Assert.Less(report.OffAxisOpenWaterGhostOrangeRatio, 0.005f,
                "Box-projected indoor probe must not leak orange arch ghosts onto open water to the left of the pavilion.");
            Assert.Less(report.FarOriginOpenWaterGhostOrangeRatio, 0.005f,
                "Water far from (0,0,0) must never shoot backwards box-projection rays into a local probe.");
            Assert.Greater(report.FullMirrorOffAxisWallReflectionDelta, 0.015f,
                "FullMirror mode must add aligned exterior wall/arch reflections off-axis.");
            Assert.Greater(report.FullMirrorFarOriginDelta, 0.010f,
                "FullMirror mode must reflect distant geometry cleanly far from (0,0,0).");
        }
    }
}
