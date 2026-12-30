using System.IO;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterRenderTestHarnessTests
    {
        [Test]
        public void RunSuite_CapturesAllOpticalSituationsAndSatisfiesFresnelPhysics()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "woter-nunit-render-" + Path.GetRandomFileName());
            try
            {
                WoterRenderSuiteReport report = WoterRenderTestHarness.RunSuite(tempDir, resolution: 128);
                Assert.AreEqual(6, report.Views.Count);
                Assert.IsTrue(File.Exists(report.LutDiagnosticSheetPath));
                Assert.IsTrue(File.Exists(report.ContactSheetPath));

                RenderViewMetric nadir = report.Views[0];
                RenderViewMetric grazing = report.Views[2];
                RenderViewMetric glint = report.Views[3];
                RenderViewMetric snell = report.Views[4];
                RenderViewMetric caustics = report.Views[5];

                Assert.Greater(grazing.MeanLuminance, nadir.MeanLuminance * 1.05f,
                    "Grazing horizon view must reflect brighter sky dome than transmitted nadir view.");
                Assert.Greater(glint.LuminanceStdDev, 0.12f,
                    "Backlit solar glint view must exhibit strong specular/sky wave contrast.");
                Assert.Greater(snell.CenterLuminance, snell.RimLuminance * 1.35f,
                    "Underwater Snell's Window must transmit brighter overhead sky inside 48.6 deg than the TIR rim.");
                Assert.Greater(caustics.LuminanceStdDev, 0.08f,
                    "Submerged caustic floor view must resolve high-contrast caustic filaments.");
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
