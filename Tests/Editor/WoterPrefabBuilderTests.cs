using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPrefabBuilderTests
    {
        [Test]
        public void BuildDefaultPackagePrefab_CreatesColliderFreeInstancedWaterPlanePrefab()
        {
            GameObject prefab = WoterPrefabBuilder.BuildDefaultPackagePrefab();
            Assert.IsNotNull(prefab);

            Assert.IsNull(prefab.GetComponent<Collider>(),
                "Water body visual plane prefab must not block players with a solid MeshCollider.");

            MeshFilter mf = prefab.GetComponent<MeshFilter>();
            MeshRenderer mr = prefab.GetComponent<MeshRenderer>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mf.sharedMesh);
            Assert.IsNotNull(mr);
            Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode);
            Assert.IsTrue(mr.receiveShadows);
            Assert.AreEqual(LightProbeUsage.BlendProbes, mr.lightProbeUsage);
            Assert.AreEqual(ReflectionProbeUsage.BlendProbesAndSkybox, mr.reflectionProbeUsage);

            Material mat = mr.sharedMaterial;
            Assert.IsNotNull(mat);
            Assert.AreEqual(WoterCompanionMaterialLocator.SurfaceShaderName, mat.shader.name);
            Assert.IsTrue(mat.enableInstancing);
            Assert.IsNotNull(mat.GetTexture("_DistortionLUT"));

            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            StringAssert.EndsWith("Prefabs/WoterBodyPlane.prefab", prefabPath);
        }
    }
}
