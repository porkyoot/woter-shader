using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterVrcMirrorConfiguratorTests
    {
        [Test]
        public void ConfigureSceneWater_SwitchesKeywordsConvertsPlaneTo2TriQuadAndCreatesBoxProbe()
        {
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName);
            Material mat = new Material(shader);
            GameObject root = new GameObject("__MirrorCfgTestRoot__");
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.transform.SetParent(root.transform, false);
            plane.transform.localScale = new Vector3(3.0f, 1.0f, 4.0f);
            plane.GetComponent<Renderer>().sharedMaterial = mat;

            try
            {
                int probesCount = WoterVrcMirrorConfigurator.ConfigureSceneWaterForMaterial(
                    mat, WoterReflectionMode.Probes);
                Assert.AreEqual(1, probesCount);
                Assert.AreEqual(WoterReflectionMode.Probes, WoterVrcMirrorConfigurator.GetReflectionMode(mat));
                Assert.IsTrue(mat.IsKeywordEnabled(WoterVrcMirrorConfigurator.ProbesKeyword));
                Assert.AreEqual(PlanarReflectionMath.WaterLayer, plane.layer);

                Transform probeTr = root.transform.Find(WoterVrcMirrorConfigurator.ProbeChildName);
                Assert.IsNotNull(probeTr);
                Assert.IsTrue(probeTr.GetComponent<ReflectionProbe>().boxProjection);

                int mirrorCount = WoterVrcMirrorConfigurator.ConfigureSceneWaterForMaterial(
                    mat, WoterReflectionMode.FullMirror);
                Assert.AreEqual(1, mirrorCount);
                Assert.AreEqual(WoterReflectionMode.FullMirror, WoterVrcMirrorConfigurator.GetReflectionMode(mat));
                Assert.IsTrue(mat.IsKeywordEnabled(WoterVrcMirrorConfigurator.FullMirrorKeyword));
                Assert.AreEqual("Quad", plane.GetComponent<MeshFilter>().sharedMesh.name);
                Assert.AreEqual(30.0f, plane.transform.localScale.x, 1e-3f);
                Assert.AreEqual(40.0f, plane.transform.localScale.y, 1e-3f);
                Assert.AreEqual(1.0f, Vector3.Dot(-plane.transform.forward, Vector3.up), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(mat);
            }
        }
    }
}
