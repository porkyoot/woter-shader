using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterWaterShadowBakerTests
    {
        [Test]
        public void BakeInMemory_EncodesSoftSunShadowRoofSkyOcclusionLocalBakedLightAndSunAzimuth()
        {
            GameObject root = new GameObject("__TestShadowBakerScene__");
            Light prevSun = RenderSettings.sun;
            try
            {
                GameObject sunGo = new GameObject("BakedSun");
                sunGo.transform.SetParent(root.transform, false);
                sunGo.transform.rotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                RenderSettings.sun = sun;

                GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.transform.SetParent(root.transform, false);
                roof.transform.position = new Vector3(0.0f, 2.5f, 0.0f);
                roof.transform.localScale = new Vector3(3.2f, 0.4f, 3.2f);

                GameObject ptGo = new GameObject("BakedLantern");
                ptGo.transform.SetParent(root.transform, false);
                ptGo.transform.position = new Vector3(0.0f, 1.0f, 0.0f);
                Light pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.intensity = 3.0f;
                pt.range = 4.0f;

                WaterShadowBakeRequest req = WaterShadowBakeRequest.Default(Vector3.zero, 12.0f);
                req.Resolution = 64;
                req.PenumbraSamples = 6;

                Texture2D map = WoterWaterShadowBaker.BakeInMemory(req, out Vector4 bounds);
                try
                {
                    Assert.AreEqual(-6.0f, bounds.x, 1e-4f);
                    Color underRoof = map.GetPixelBilinear(0.5f, 0.5f);
                    Color openSky = map.GetPixelBilinear(0.90f, 0.90f);

                    Assert.Less(underRoof.r, 0.10f, "Water directly under roof must be in baked sun shadow.");
                    Assert.Greater(openSky.r, 0.90f, "Exposed water must have full sun visibility.");
                    Assert.Less(underRoof.g, openSky.g, "Roof must reduce baked sky ambient visibility.");
                    Assert.Greater(underRoof.b, 0.10f, "Local baked Point light under roof must be captured in B channel.");
                    Assert.Greater(openSky.a, 0.02f, "Sun azimuth must be encoded in A channel.");
                }
                finally
                {
                    Object.DestroyImmediate(map);
                }
            }
            finally
            {
                RenderSettings.sun = prevSun;
                Object.DestroyImmediate(root);
            }
        }
    }
}
