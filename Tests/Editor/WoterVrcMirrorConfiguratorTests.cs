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
                int count = WoterVrcMirrorConfigurator.ConfigureSceneWaterForMaterial(
                    mat, WoterReflectionMode.AvatarMirrorAndProbes);
                Assert.AreEqual(1, count);
                Assert.AreEqual(WoterReflectionMode.AvatarMirrorAndProbes, WoterVrcMirrorConfigurator.GetReflectionMode(mat));
                Assert.IsTrue(mat.IsKeywordEnabled(WoterVrcMirrorConfigurator.AvatarHybridKeyword));
                Assert.AreEqual(PlanarReflectionMath.WaterLayer, plane.layer);

                // Plane (10x10 at scale 3x4 = 30x40m) must convert in-place to 2-tri Quad facing +Y (-forward == +Y).
                Assert.AreEqual("Quad", plane.GetComponent<MeshFilter>().sharedMesh.name);
                Assert.AreEqual(30.0f, plane.transform.localScale.x, 1e-3f);
                Assert.AreEqual(40.0f, plane.transform.localScale.y, 1e-3f);
                Assert.AreEqual(1.0f, Vector3.Dot(-plane.transform.forward, Vector3.up), 1e-4f);

                Transform probeTr = root.transform.Find(WoterVrcMirrorConfigurator.ProbeChildName);
                Assert.IsNotNull(probeTr);
                Assert.IsTrue(probeTr.GetComponent<ReflectionProbe>().boxProjection);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(mat);
            }
        }
    }
}
