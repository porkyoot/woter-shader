using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterAdaptiveQualityControllerTests
    {
        [Test]
        public void AdaptiveController_AppliesTierToMaterialsTogglesProjectorAndAutoScalesBelow40Fps()
        {
            Material surface = new Material(Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName));
            Material floor = new Material(Shader.Find(WoterCompanionMaterialLocator.CausticFloorShaderName));
            Material projMat = new Material(Shader.Find(WoterCompanionMaterialLocator.ProjectorShaderName));
            GameObject host = new GameObject("__TestAdaptiveHost__");
            GameObject projGo = new GameObject("__TestProjectorObj__");

            try
            {
                WoterAdaptiveQualityController ctrl = host.AddComponent<WoterAdaptiveQualityController>();
                ctrl.ConfigureTargets(surface, floor, projMat, projGo);
                ctrl.ApplyPresetTier(WaterQualityTier.High, pauseAuto: false);

                Assert.IsTrue(projGo.activeSelf);
                Assert.AreEqual(1.0f, surface.GetFloat("_DynamicWaveStrength"), 1e-4f);

                // Warmup + sustained 25 FPS drops High -> Medium -> disables dynamic wakes!
                for (int i = 0; i < 200; i++) ctrl.TickAdaptiveFps(1.0f / 60.0f);
                for (int i = 0; i < 80; i++) ctrl.TickAdaptiveFps(1.0f / 25.0f);
                Assert.AreEqual(WaterQualityTier.Medium, ctrl.ActiveSettings.Tier);
                Assert.AreEqual(0.0f, surface.GetFloat("_DynamicWaveStrength"), 1e-4f);

                // Fine custom edit pauses Auto FPS and applies exact viscosity & IOR immediately.
                WaterQualitySettings custom = ctrl.ActiveSettings;
                custom.Viscosity = 2.8f;
                custom.WaterIor = 1.48f;
                custom.WallProjectorEnabled = false;
                ctrl.ApplyCustomSettings(custom);

                Assert.IsTrue(ctrl.ActiveSettings.IsCustom);
                Assert.IsFalse(ctrl.IsAutoFpsEnabled);
                Assert.IsFalse(projGo.activeSelf);
                Assert.AreEqual(2.8f, surface.GetFloat("_Viscosity"), 1e-4f);
                Assert.AreEqual(1.48f, floor.GetFloat("_WaterIOR"), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(projGo);
                Object.DestroyImmediate(surface);
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(projMat);
            }
        }
    }
}
