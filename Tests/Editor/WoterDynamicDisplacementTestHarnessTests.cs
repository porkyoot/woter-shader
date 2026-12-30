using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDynamicDisplacementTestHarnessTests
    {
        [Test]
        public void RenderVerificationSheet_ProducesConnectedWakeBounceProjectorAndAutoSleep()
        {
            string outDir = Path.Combine(
                Path.GetTempPath(), "woter-shoder-dynamic-displacement-test");
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(
                WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            if (lut == null) lut = WoterDistortionLutBaker.BakeDefaultPackageLut();

            DynamicDisplacementTestReport report = WoterDynamicDisplacementTestHarness.RenderVerificationSheet(
                lut, LutBakeSettings.Default, outDir);

            Assert.IsTrue(File.Exists(report.ContactSheetPath), "Contact sheet PNG must exist.");
            Assert.Greater(report.WakeVsCalmSurfaceDelta, 0.008f,
                "Connected wake must visibly perturb surface & floor caustics.");
            Assert.Greater(report.EdgeBouncePeakHeight, 0.015f,
                "Wave bouncing off mesh edge must maintain measurable reflected height.");
            Assert.Greater(report.ProjectorWakeDelta, 0.003f,
                "Indoor pool wall/ceiling projector must react to the unified dynamic LUT wake.");
            Assert.AreEqual(0.0f, report.SleptResidualFade, 1e-5f,
                "Artificial fade-out must cleanly reach 0.0 on sleep.");
            Assert.AreEqual(0, report.SleepExtraBlits,
                "Auto-sleep must perform 0 GPU blits while calm.");
        }
    }
}
