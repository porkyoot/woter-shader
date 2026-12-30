using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterMaterialSyncRulesTests
    {
        [Test]
        public void SharedRules_DetectDynamicWaveStrengthAndToggleDivergence()
        {
            Material surface = new Material(Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName));
            Material floor = new Material(Shader.Find(WoterCompanionMaterialLocator.CausticFloorShaderName));
            try
            {
                WoterMaterialSyncService.SyncSharedSettings(surface, floor);
                Assert.IsTrue(WoterMaterialSyncRules.AreKeywordTogglesEqual(surface, floor));
                Assert.IsTrue(WoterMaterialSyncRules.AreSharedFloatsEqual(surface, floor));

                surface.SetFloat("_DynamicWaveStrength", 2.25f);
                Assert.IsFalse(WoterMaterialSyncRules.AreSharedFloatsEqual(surface, floor));

                WoterMaterialSyncService.SetKeywordToggleEnabled(
                    surface,
                    WoterMaterialSyncService.EnableDynamicWavesProp,
                    WoterMaterialSyncService.DynamicWavesKeyword,
                    false);
                Assert.IsFalse(WoterMaterialSyncRules.AreKeywordTogglesEqual(surface, floor));
            }
            finally
            {
                Object.DestroyImmediate(surface);
                Object.DestroyImmediate(floor);
            }
        }
    }
}
