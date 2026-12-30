using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class LutDiagnosticSheetRendererTests
    {
        [Test]
        public void RenderPng_EmitsValid2x2QuadDiagnosticImage()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(32, 133742);
            Color32[] pixels = WoterDistortionLutBaker.SynthesizePixels(cfg);
            byte[] png = LutDiagnosticSheetRenderer.RenderPng(pixels, cfg);

            Assert.IsNotNull(png);
            Assert.Greater(png.Length, 512);

            Texture2D decoded = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(decoded.LoadImage(png));
                Assert.AreEqual(64, decoded.width);
                Assert.AreEqual(64, decoded.height);
            }
            finally
            {
                Object.DestroyImmediate(decoded);
            }
        }
    }
}
