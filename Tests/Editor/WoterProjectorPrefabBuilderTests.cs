using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterProjectorPrefabBuilderTests
    {
        [Test]
        public void BuildDefaultProjectorAssets_CreatesColliderFreeDepthVolumePrefabSyncedToSurfaceLut()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            Material surfaceMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
            Material projMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterProjectorPrefabBuilder.ProjectorMaterialFileName);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                pkgRoot + "/Prefabs/" + WoterProjectorPrefabBuilder.ProjectorPrefabFileName);

            Assert.IsNotNull(projMat);
            Assert.IsNotNull(prefab);
            Assert.IsNull(prefab.GetComponent<Collider>(), "Projector volume prefab must not block VRChat players.");
            Assert.AreEqual(ShadowCastingMode.Off, prefab.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreSame(surfaceMat, WoterCompanionMaterialLocator.ResolveCompanion(projMat));
            Assert.IsTrue(WoterMaterialSyncService.AreSharedSettingsSynced(surfaceMat, projMat));

            WoterProjectorPrefabBuilder.SetProjectorMode(projMat, WoterProjectorMode.SurfaceOverlay);
            Assert.AreEqual(WoterProjectorMode.SurfaceOverlay, WoterProjectorPrefabBuilder.GetProjectorMode(projMat));
            Assert.AreEqual((float)CullMode.Back, projMat.GetFloat("_Cull"), 1e-4f);

            WoterProjectorPrefabBuilder.SetProjectorMode(projMat, WoterProjectorMode.DepthVolume);
            Assert.AreEqual((float)CullMode.Front, projMat.GetFloat("_Cull"), 1e-4f);
            Assert.AreEqual((float)CompareFunction.GreaterEqual, projMat.GetFloat("_ZTest"), 1e-4f);
        }
    }
}
