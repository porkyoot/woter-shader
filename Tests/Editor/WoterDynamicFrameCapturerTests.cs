using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDynamicFrameCapturerTests
    {
        [Test]
        public void ComputeMeanRgbDeltaAndWriteContactSheet_ProducesValid2x2Png()
        {
            Color[] dark = new Color[16];
            Color[] bright = new Color[16];
            for (int i = 0; i < 16; i++)
            {
                dark[i] = Color.black;
                bright[i] = Color.white;
            }

            Assert.AreEqual(1.0f, WoterDynamicFrameCapturer.ComputeMeanRgbDelta(dark, bright), 1e-4f);
            Assert.AreEqual(0.0f, WoterDynamicFrameCapturer.ComputeMeanRgbDelta(dark, dark), 1e-5f);

            string outPath = Path.Combine(Path.GetTempPath(), "woter-capturer-unit-test.png");
            try
            {
                WoterDynamicFrameCapturer.WriteContactSheet2x2(new[] { dark, bright, bright, dark }, 4, outPath);
                Assert.IsTrue(File.Exists(outPath));
                Assert.Greater(new FileInfo(outPath).Length, 32);
            }
            finally
            {
                if (File.Exists(outPath)) File.Delete(outPath);
            }
        }
    }
}
