using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterEnvironmentColorBakerTests
    {
        [Test]
        public void WaterSurfaceMaterial_HasAutoEnvironmentBakeEnabledByDefault()
        {
            Material waterMat = new Material(Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName));
            try
            {
                Assert.IsTrue(WoterEnvironmentColorBaker.IsAutoBakeEnabled(waterMat));
                Assert.AreEqual(FluidOpticsAndViscosityMath.DefaultWaterIor, waterMat.GetFloat("_WaterIOR"), 1e-4f);
                Assert.AreEqual(FluidOpticsAndViscosityMath.DefaultWaterViscosity, waterMat.GetFloat("_Viscosity"), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(waterMat);
            }
        }

        [Test]
        public void AutoRefreshIfEnvironmentChanged_AdaptsHorizonTintWhenSkyboxChangesFromDaylightToSunset()
        {
            Material prevSkybox = RenderSettings.skybox;
            Light prevSun = RenderSettings.sun;

            Shader skyShader = Shader.Find("Skybox/Procedural");
            Material daySky = new Material(skyShader);
            daySky.SetColor("_SkyTint", new Color(0.28f, 0.52f, 0.92f, 1.0f));
            Material sunsetSky = new Material(skyShader);
            sunsetSky.SetColor("_SkyTint", new Color(0.95f, 0.36f, 0.14f, 1.0f));

            Material waterMat = new Material(Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName));
            GameObject sunGo = new GameObject("__TestEnvBakerSun__");

            try
            {
                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = Color.white;
                sunGo.transform.rotation = Quaternion.Euler(50.0f, 0.0f, 0.0f);

                RenderSettings.skybox = daySky;
                RenderSettings.sun = sun;
                WoterEnvironmentColorBaker.BakeFromActiveScene(waterMat, recordUndo: false);
                Color dayHor = waterMat.GetColor("_HorizonSkyColor");

                RenderSettings.skybox = sunsetSky;
                sun.color = new Color(1.0f, 0.48f, 0.18f, 1.0f);
                sunGo.transform.rotation = Quaternion.Euler(8.0f, 0.0f, 0.0f);

                Assert.IsTrue(WoterEnvironmentColorBaker.AutoRefreshIfEnvironmentChanged(waterMat));
                Assert.IsFalse(WoterEnvironmentColorBaker.AutoRefreshIfEnvironmentChanged(waterMat));

                Color sunsetHor = waterMat.GetColor("_HorizonSkyColor");
                Assert.Greater(sunsetHor.r / Mathf.Max(sunsetHor.b, 1e-4f), dayHor.r / Mathf.Max(dayHor.b, 1e-4f));
            }
            finally
            {
                RenderSettings.skybox = prevSkybox;
                RenderSettings.sun = prevSun;
                Object.DestroyImmediate(sunGo);
                Object.DestroyImmediate(daySky);
                Object.DestroyImmediate(sunsetSky);
                Object.DestroyImmediate(waterMat);
            }
        }
    }
}
