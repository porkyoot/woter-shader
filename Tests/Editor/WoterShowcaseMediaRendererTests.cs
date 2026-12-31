using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterShowcaseMediaRendererTests
    {
        [Test]
        public void RenderSequences_ProduceDistinctAnimatedWaveAndWakeFrames()
        {
            string baseDir = Path.Combine(Path.GetTempPath(), "woter-showcase-renderer-test");
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(
                WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            if (lut == null) lut = WoterDistortionLutBaker.BakeDefaultPackageLut();

            ShowcaseSequenceReport waves = WoterShowcaseMediaRenderer.RenderDispersiveWaveSequence(
                lut, Path.Combine(baseDir, "waves"), 3);
            ShowcaseSequenceReport wakes = WoterShowcaseMediaRenderer.RenderDynamicWakeLoopSequence(
                lut, Path.Combine(baseDir, "wakes"), 3);

            Assert.IsTrue(File.Exists(waves.FirstFramePath), "First dispersive wave frame PNG must exist.");
            Assert.IsTrue(File.Exists(waves.LastFramePath), "Last dispersive wave frame PNG must exist.");
            Assert.Greater(waves.MeanMotionDelta, 0.002f, "Animated waves must visibly move between frames.");

            Assert.IsTrue(File.Exists(wakes.FirstFramePath), "First dynamic wake frame PNG must exist.");
            Assert.IsTrue(File.Exists(wakes.LastFramePath), "Last dynamic wake frame PNG must exist.");
            Assert.Greater(wakes.MeanMotionDelta, 0.002f, "Dynamic wake loop must visibly move between frames.");
        }
    }
}
