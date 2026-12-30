using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterShadowTestHarnessTests
    {
        [Test]
        public void ShadowPipeline_SyncsBakedShadowMapAcrossCompanionsAndAttenuatesSpecularCausticsAndCeiling()
        {
            Material surface = new Material(Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName));
            Material floor = new Material(Shader.Find(WoterCompanionMaterialLocator.CausticFloorShaderName));
            Texture2D dummyMap = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            try
            {
                Vector4 bounds = new Vector4(-8.0f, -8.0f, 0.0625f, 0.0625f);
                WoterWaterShadowBaker.AssignBakedShadowMap(surface, dummyMap, bounds, WoterShadowMode.Baked);
                WoterMaterialSyncService.SyncSharedSettings(surface, floor);

                Assert.AreEqual(WoterShadowMode.Baked, WoterShadowsAccordionSection.GetShadowMode(floor));
                Assert.AreSame(dummyMap, floor.GetTexture(WoterShadowsAccordionSection.BakedShadowMapProp));
                Assert.AreEqual(bounds, floor.GetVector(WoterShadowsAccordionSection.BakedShadowBoundsProp));
            }
            finally
            {
                Object.DestroyImmediate(dummyMap);
                Object.DestroyImmediate(surface);
                Object.DestroyImmediate(floor);
            }

            string outDir = Path.Combine(Path.GetTempPath(), "woter-shadow-verification-test");
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(
                WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            if (lut == null) lut = WoterDistortionLutBaker.BakeDefaultPackageLut();

            ShadowVerificationReport report = WoterShadowTestHarness.RenderShadowVerificationSheet(
                lut, LutBakeSettings.Default, outDir);

            Assert.IsTrue(File.Exists(report.ContactSheetPath));
            Assert.AreEqual(0, report.StaticExtraShadowRenders);
            Assert.Greater(report.RealtimeSurfaceAndCausticShadowDelta, 0.012f);
            Assert.Greater(report.RealtimeCeilingPatternShadowDelta, 0.004f);
            Assert.Greater(report.BakedShadowVsUnshadowedDelta, 0.015f);
        }
    }
}
