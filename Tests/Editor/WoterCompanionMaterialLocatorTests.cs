using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterCompanionMaterialLocatorTests
    {
        [Test]
        public void ResolveCompanionAndSyncSceneY_LinksDefaultMaterialsAndReadsActivePlaneElevation()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            Material surfaceMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.FloorMaterialFileName);

            Assert.IsTrue(WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(surfaceMat));
            Assert.IsTrue(WoterCompanionMaterialLocator.IsCausticFloorMaterial(floorMat));
            Assert.AreSame(floorMat, WoterCompanionMaterialLocator.ResolveCompanion(surfaceMat));
            Assert.AreSame(surfaceMat, WoterCompanionMaterialLocator.ResolveCompanion(floorMat));

            Material tempFloor = new Material(floorMat.shader);
            GameObject tempPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            try
            {
                tempPlane.transform.position = new Vector3(0.0f, 1.375f, 0.0f);
                tempPlane.GetComponent<Renderer>().sharedMaterial = surfaceMat;

                bool syncedY = WoterCompanionMaterialLocator.TrySyncWaterSurfaceYFromScene(tempFloor, surfaceMat);
                Assert.IsTrue(syncedY);
                Assert.AreEqual(1.375f, tempFloor.GetFloat("_WaterSurfaceY"), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(tempPlane);
                Object.DestroyImmediate(tempFloor);
            }
        }
    }
}
