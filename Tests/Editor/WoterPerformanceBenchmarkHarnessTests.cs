using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPerformanceBenchmarkHarnessTests
    {
        [Test]
        public void RunTelemetryPass_MeasuresFinitePositiveGpuFrameTimingsAcrossAllSubsystems()
        {
            string outDir = Path.Combine(Path.GetTempPath(), "woter-telemetry-unit");
            WoterTelemetryReport report = WoterPerformanceBenchmarkHarness.RunTelemetryPass("UnitCheck", outDir, null);

            Assert.Greater(report.BaselineOpaqueMs, 0.0f, "GPU-fenced baseline render time must be positive.");
            Assert.Greater(report.FullStackTotalMs, 0.0f, "Full-stack render time must be positive.");
            Assert.IsTrue(File.Exists(Path.Combine(outDir, "telemetry_UnitCheck.json")));
        }
    }
}
