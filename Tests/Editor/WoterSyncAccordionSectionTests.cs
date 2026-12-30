using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterSyncAccordionSectionTests
    {
        [Test]
        public void EvaluateStatus_ReportsLockedAndSyncedOnDefaultPackageMaterialsAndDetectsDrift()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            Material surfaceMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.FloorMaterialFileName);

            WoterSyncStatus initial = WoterSyncAccordionSection.EvaluateStatus(surfaceMat);
            Assert.AreSame(floorMat, initial.Companion);
            Assert.IsTrue(initial.IsLocked);
            Assert.IsTrue(initial.IsSynced);

            float originalWind = surfaceMat.GetFloat("_WindAngleDeg");
            try
            {
                surfaceMat.SetFloat("_WindAngleDeg", originalWind + 45.0f);
                WoterSyncStatus drifted = WoterSyncAccordionSection.EvaluateStatus(surfaceMat);
                Assert.IsFalse(drifted.IsSynced);

                Assert.IsTrue(WoterMaterialSyncService.PropagateIfLocked(surfaceMat));
                WoterSyncStatus resynced = WoterSyncAccordionSection.EvaluateStatus(surfaceMat);
                Assert.IsTrue(resynced.IsSynced);
                Assert.AreEqual(originalWind + 45.0f, floorMat.GetFloat("_WindAngleDeg"), 1e-4f);
            }
            finally
            {
                surfaceMat.SetFloat("_WindAngleDeg", originalWind);
                WoterMaterialSyncService.PropagateIfLocked(surfaceMat);
            }
        }
    }
}
