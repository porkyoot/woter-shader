using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterTestSceneBuilderTests
    {
        [Test]
        public void BuildOpticalTestTank_SpawnsValidMaterialsWithoutErrorShaderAndCleansUp()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(32, 99);
            Color32[] pixels = WoterDistortionLutBaker.SynthesizePixels(cfg);
            Texture2D lut = WoterDistortionLutBaker.CreateInMemoryLutTexture(pixels, cfg.Resolution);

            try
            {
                GameObject rootRef;
                using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lut, cfg))
                {
                    rootRef = rig.Root;
                    Assert.IsNotNull(rig.WaterMaterial);
                    Assert.IsNotNull(rig.FloorMaterial);
                    Assert.AreNotEqual("Hidden/InternalErrorShader", rig.WaterMaterial.shader.name);
                    Assert.AreNotEqual("Hidden/InternalErrorShader", rig.FloorMaterial.shader.name);
                    Assert.AreEqual(2996, rig.WaterMaterial.renderQueue);
                }

                Assert.IsTrue(rootRef == null, "Disposing WoterTestSceneRig must destroy temporary scene objects.");
            }
            finally
            {
                Object.DestroyImmediate(lut);
            }
        }
    }
}
