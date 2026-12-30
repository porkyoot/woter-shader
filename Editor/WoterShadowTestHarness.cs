using System.IO;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    public struct ShadowVerificationReport
    {
        public float RealtimeSurfaceAndCausticShadowDelta;
        public float RealtimeCeilingPatternShadowDelta;
        public float BakedShadowVsUnshadowedDelta;
        public int StaticExtraShadowRenders;
        public string ContactSheetPath;
    }

    /// <summary>
    /// Calibrated 2x2 GPU visual verification harness for Realtime & Baked Water Shadows:
    ///   Top-Left     : Shadows Off baseline (unoccluded solar glint, floor caustics, ceiling patterns)
    ///   Top-Right    : Realtime Shadows cutting across water specular reflection + underwater caustics
    ///   Bottom-Left  : Skylight indoor pool where water-plane shadows attenuate wall & ceiling patterns
    ///   Bottom-Right : Pure Baked Lights & Soft Shadows mode (realtime Sun & Point light disabled = 0.00 ms!)
    /// </summary>
    public static class WoterShadowTestHarness
    {
        private const int TileSize = 320;

        public static ShadowVerificationReport RenderShadowVerificationSheet(
            Texture2D lutTexture,
            LutBakeSettings settings,
            string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            string sheetPath = Path.Combine(outputDir, "14_shadows_realtime_baked_2x2.png");

            using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lutTexture, settings))
            {
                WoterRealtimeSunShadowMap rtShadow = SetupShadowOccludersAndSun(rig);
                Material projMat = SetupSkylightProjectorRoom(rig, lutTexture);

                Vector3 extCam = new Vector3(0.0f, 3.6f, -5.8f);
                Vector3 extLook = new Vector3(0.0f, -0.35f, 2.2f);
                Vector3 roomCam = new Vector3(0.0f, 1.75f, 2.4f);
                Vector3 roomLook = new Vector3(0.0f, 2.25f, 11.5f);

                // Tile 1: Shadows Off baseline.
                SetAllShadowModes(rig, projMat, WoterShadowMode.Off);
                Color[] offExterior = WoterDynamicFrameCapturer.CaptureFrame(extCam, extLook, TileSize);
                Color[] offRoom = WoterDynamicFrameCapturer.CaptureFrame(roomCam, roomLook, TileSize);

                // Tile 2 & Tile 3: Realtime Shadows on specular reflection, floor caustics, and ceiling patterns.
                SetAllShadowModes(rig, projMat, WoterShadowMode.Realtime);
                rtShadow.ForceRenderNow();
                int rendersBeforeIdle = rtShadow.TotalShadowRenders;
                rtShadow.SendMessage("LateUpdate");
                int extraStaticRenders = rtShadow.TotalShadowRenders - rendersBeforeIdle;

                Color[] rtExterior = WoterDynamicFrameCapturer.CaptureFrame(extCam, extLook, TileSize);
                Color[] rtRoom = WoterDynamicFrameCapturer.CaptureFrame(roomCam, roomLook, TileSize);

                // Tile 4: Pure Baked Lights & Soft Shadows with realtime lights turned OFF.
                Color[] bakedExterior = CapturePureBakedTile(rig, projMat, rtShadow);

                WoterDynamicFrameCapturer.WriteContactSheet2x2(
                    new[] { offExterior, rtExterior, rtRoom, bakedExterior }, TileSize, sheetPath);

                return new ShadowVerificationReport
                {
                    RealtimeSurfaceAndCausticShadowDelta = WoterDynamicFrameCapturer.ComputeMeanRgbDelta(offExterior, rtExterior),
                    RealtimeCeilingPatternShadowDelta = WoterDynamicFrameCapturer.ComputeMeanRgbDelta(offRoom, rtRoom),
                    BakedShadowVsUnshadowedDelta = WoterDynamicFrameCapturer.ComputeMeanRgbDelta(offExterior, bakedExterior),
                    StaticExtraShadowRenders = extraStaticRenders,
                    ContactSheetPath = sheetPath
                };
            }
        }

        private static WoterRealtimeSunShadowMap SetupShadowOccludersAndSun(WoterTestSceneRig rig)
        {
            // Backlit sun shining toward camera (-Z) so the bright solar specular glint path crosses the bridge shadow!
            rig.SunLight.transform.rotation = Quaternion.Euler(34.0f, 196.0f, 0.0f);
            rig.SunLight.shadows = LightShadows.Soft;
            rig.SunLight.shadowStrength = 0.92f;

            rig.WaterMaterial.SetFloat("_SunGlintIntensity", 1.55f);
            rig.WaterMaterial.SetFloat("_ShadowStrength", 0.95f);
            rig.WaterMaterial.SetFloat("_ShadowSpecSuppression", 0.72f);
            rig.FloorMaterial.SetFloat("_ShadowStrength", 0.95f);

            Material stone = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.74f, 0.76f, 0.78f, 1.0f));
            rig.TrackAsset(stone);

            // Overhanging bridge canopy casting a diagonal backlit shadow right across the solar glint path & seabed.
            SpawnBox(rig.Root.transform, new Bounds(new Vector3(-1.4f, 2.2f, 3.2f), new Vector3(5.6f, 0.45f, 2.2f)), stone);
            SpawnBox(rig.Root.transform, new Bounds(new Vector3(-4.1f, 0.8f, 3.2f), new Vector3(0.6f, 3.2f, 2.0f)), stone);

            GameObject shadowGo = new GameObject("__TestSunShadowMap__");
            shadowGo.transform.SetParent(rig.Root.transform, false);
            shadowGo.transform.position = new Vector3(0.0f, 0.0f, 5.5f);
            WoterRealtimeSunShadowMap rtShadow = shadowGo.AddComponent<WoterRealtimeSunShadowMap>();
            rtShadow.DomainHalfExtent = 14.0f;
            rtShadow.ExplicitSunLight = rig.SunLight;
            return rtShadow;
        }

        private static Material SetupSkylightProjectorRoom(WoterTestSceneRig rig, Texture2D lut)
        {
            Material wallMat = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.76f, 0.78f, 0.80f, 1.0f));
            Material projMat = new Material(Shader.Find(WoterCompanionMaterialLocator.ProjectorShaderName));
            WoterProjectorPrefabBuilder.ApplyDefaultProjectorProperties(projMat, lut);
            projMat.SetFloat("_WaterSurfaceY", 0.0f);
            projMat.SetFloat("_CausticIntensity", 1.35f);
            projMat.SetFloat("_SunInfluence", 1.15f);
            projMat.SetFloat("_IndoorBounceStrength", 0.16f);
            projMat.SetFloat("_ShadowStrength", 0.95f);
            rig.TrackAsset(wallMat);
            rig.TrackAsset(projMat);

            // Half-roofed skylight pavilion: Left side roofed (shadows water below!), Right side open skylight!
            SpawnBox(rig.Root.transform, new Bounds(new Vector3(-4.8f, 2.1f, 9.5f), new Vector3(0.4f, 4.4f, 6.4f)), wallMat);
            SpawnBox(rig.Root.transform, new Bounds(new Vector3( 4.8f, 2.1f, 9.5f), new Vector3(0.4f, 4.4f, 6.4f)), wallMat);
            SpawnBox(rig.Root.transform, new Bounds(new Vector3( 0.0f, 2.1f, 12.6f), new Vector3(10.0f, 4.4f, 0.4f)), wallMat);
            SpawnBox(rig.Root.transform, new Bounds(new Vector3(-2.5f, 4.2f, 9.5f), new Vector3(4.8f, 0.35f, 6.4f)), wallMat);
            SpawnBox(rig.Root.transform, new Bounds(new Vector3( 2.4f, 4.2f, 11.4f), new Vector3(5.0f, 0.35f, 2.6f)), wallMat);

            GameObject projBox = SpawnBox(
                rig.Root.transform, new Bounds(new Vector3(0.0f, 2.2f, 9.5f), new Vector3(10.2f, 4.7f, 6.8f)), projMat);
            projBox.layer = 2;
            return projMat;
        }

        private static Color[] CapturePureBakedTile(
            WoterTestSceneRig rig,
            Material projMat,
            WoterRealtimeSunShadowMap rtShadow)
        {
            Light pt = CreateBakedLantern(rig.Root.transform);
            WaterShadowBakeRequest req = new WaterShadowBakeRequest
            {
                DomainCenter = new Vector3(0.0f, 0.0f, 5.5f),
                DomainSizeMeters = 28.0f,
                Resolution = 128,
                PenumbraSamples = 8,
                SolarConeHalfAngleDeg = 1.8f
            };

            Texture2D bakedMap = WoterWaterShadowBaker.BakeInMemory(req, out Vector4 bounds);
            rig.TrackAsset(bakedMap);

            Material[] mats = { rig.WaterMaterial, rig.FloorMaterial, projMat };
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i].SetTexture("_BakedShadowMap", bakedMap);
                mats[i].SetVector("_BakedShadowBounds", bounds);
                WoterShadowsAccordionSection.SetShadowMode(mats[i], WoterShadowMode.Baked);
            }

            Color prevAmbient = RenderSettings.ambientLight;
            UnityEngine.Rendering.AmbientMode prevMode = RenderSettings.ambientMode;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.54f, 0.64f, 1.0f);
            try
            {
                rig.SunLight.enabled = false;
                pt.enabled = false;
                rtShadow.enabled = false;
                return WoterDynamicFrameCapturer.CaptureFrame(
                    new Vector3(0.0f, 3.6f, -5.8f), new Vector3(0.0f, -0.35f, 2.2f), TileSize);
            }
            finally
            {
                RenderSettings.ambientMode = prevMode;
                RenderSettings.ambientLight = prevAmbient;
            }
        }

        private static Light CreateBakedLantern(Transform parent)
        {
            GameObject ptGo = new GameObject("WarmBakedLantern");
            ptGo.transform.SetParent(parent, false);
            ptGo.transform.position = new Vector3(-2.2f, 1.1f, 1.6f);
            Light pt = ptGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.78f, 0.42f, 1.0f);
            pt.intensity = 2.4f;
            pt.range = 6.5f;
            return pt;
        }

        private static void SetAllShadowModes(WoterTestSceneRig rig, Material projMat, WoterShadowMode mode)
        {
            WoterShadowsAccordionSection.SetShadowMode(rig.WaterMaterial, mode);
            WoterShadowsAccordionSection.SetShadowMode(rig.FloorMaterial, mode);
            WoterShadowsAccordionSection.SetShadowMode(projMat, mode);
        }

        private static GameObject SpawnBox(Transform parent, Bounds b, Material mat)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.transform.SetParent(parent, false);
            c.transform.position = b.center;
            c.transform.localScale = b.size;
            c.GetComponent<Renderer>().sharedMaterial = mat;
            return c;
        }
    }
}
