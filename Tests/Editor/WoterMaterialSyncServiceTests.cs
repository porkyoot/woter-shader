using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterMaterialSyncServiceTests
    {
        [Test]
        public void SyncSharedSettings_LocksByDefaultAndSyncsLutWindOpticsAndOptionalAnimation()
        {
            Shader surfaceShader = Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName);
            Shader floorShader = Shader.Find(WoterCompanionMaterialLocator.CausticFloorShaderName);
            Material surface = new Material(surfaceShader);
            Material floor = new Material(floorShader);
            Texture2D customLut = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);

            try
            {
                Assert.IsTrue(WoterMaterialSyncService.IsSyncLocked(surface), "Sync lock must default to ON.");
                Assert.IsTrue(WoterMaterialSyncService.IsSyncLocked(floor), "Sync lock must default to ON.");

                surface.SetTexture("_DistortionLUT", customLut);
                surface.SetFloat("_WindAngleDeg", 142.5f);
                surface.SetFloat("_WaveTiling", 0.39f);
                surface.SetFloat("_BasinDepth", 4.75f);
                surface.SetFloat("_RippleStrength", 1.45f);
                surface.SetFloat("_WaterIOR", 1.41f);
                surface.SetFloat("_WaveSpeed", 2.15f);
                WoterMaterialSyncService.SetAnimationEnabled(surface, false);

                Assert.IsFalse(WoterMaterialSyncService.AreSharedSettingsSynced(surface, floor));

                WoterMaterialSyncService.SyncSharedSettings(surface, floor);
                Assert.IsTrue(WoterMaterialSyncService.AreSharedSettingsSynced(surface, floor));
                Assert.AreSame(customLut, floor.GetTexture("_DistortionLUT"));
                Assert.AreEqual(142.5f, floor.GetFloat("_WindAngleDeg"), 1e-4f);
                Assert.AreEqual(0.39f, floor.GetFloat("_WaveTiling"), 1e-4f);
                Assert.AreEqual(4.75f, floor.GetFloat("_BasinDepth"), 1e-4f);
                Assert.AreEqual(1.45f, floor.GetFloat("_RippleStrength"), 1e-4f);
                Assert.AreEqual(1.41f, floor.GetFloat("_WaterIOR"), 1e-4f);
                Assert.AreEqual(2.15f, floor.GetFloat("_WaveSpeed"), 1e-4f);
                Assert.IsFalse(WoterMaterialSyncService.IsAnimationEnabled(floor));
                Assert.IsFalse(floor.IsKeywordEnabled(WoterMaterialSyncService.AnimationKeyword));

                // Unlocking stops automatic propagation so independent tuning is respected.
                floor.SetFloat(WoterMaterialSyncService.SyncLockProp, 0.0f);
                Assert.IsFalse(WoterMaterialSyncService.PropagateIfLocked(floor));
            }
            finally
            {
                Object.DestroyImmediate(customLut);
                Object.DestroyImmediate(surface);
                Object.DestroyImmediate(floor);
            }
        }
    }
}
