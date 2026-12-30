using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDistortionLutBakerTests
    {
        [Test]
        public void SynthesizeAndCreateTexture_ProducesLinearMipmappedRepeatTexture()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(64, 133742);
            Color32[] pixels = WoterDistortionLutBaker.SynthesizePixels(cfg);
            Assert.AreEqual(64 * 64, pixels.Length);

            Texture2D tex = WoterDistortionLutBaker.CreateInMemoryLutTexture(pixels, cfg.Resolution);
            try
            {
                Assert.AreEqual(TextureWrapMode.Repeat, tex.wrapMode);
                Assert.AreEqual(FilterMode.Trilinear, tex.filterMode);
                Assert.Greater(tex.mipmapCount, 1);
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }
    }
}
