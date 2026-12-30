using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterTelemetryReportTests
    {
        [Test]
        public void ComputeTotalWoterOverheadMs_ReturnsExactDeltaAboveOpaqueSceneBaseline()
        {
            WoterTelemetryReport report = new WoterTelemetryReport
            {
                PassLabel = "Pass3",
                BaselineOpaqueMs = 0.25f,
                FullStackTotalMs = 0.55f
            };

            Assert.AreEqual(0.30f, report.ComputeTotalWoterOverheadMs(), 1e-5f);
        }
    }
}
