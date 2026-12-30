using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterFeatureSectionSpecTests
    {
        [Test]
        public void DynamicWavesToggleSpec_ReadsAndWritesKeywordAndFloatProperty()
        {
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName);
            Assert.IsNotNull(shader);
            Material mat = new Material(shader);
            try
            {
                WoterFeatureSectionSpec spec = WoterFeatureSectionSpec.OptionalToggle(
                    "dynamic_waves",
                    "Dynamic Waves & Wakes (Optional)",
                    WoterMaterialSyncService.EnableDynamicWavesProp,
                    "_DynamicWaveStrength");

                spec.WriteToggle(new Object[] { mat }, false);
                Assert.IsFalse(spec.ReadToggle(mat));
                Assert.IsFalse(mat.IsKeywordEnabled(WoterMaterialSyncService.DynamicWavesKeyword));

                spec.WriteToggle(new Object[] { mat }, true);
                Assert.IsTrue(spec.ReadToggle(mat));
                Assert.IsTrue(mat.IsKeywordEnabled(WoterMaterialSyncService.DynamicWavesKeyword));
            }
            finally
            {
                Object.DestroyImmediate(mat);
            }
        }
    }
}
