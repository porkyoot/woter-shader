using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Verifies water and underwater caustic reactivity across five Unity lighting states:
    /// Noon primary sun, Rotated golden-hour sunset, Night baseline, Added 2nd sun (ForwardAdd), and 100% Baked SH GI.
    /// </summary>
    public static class WoterLightingTestHarness
    {
        private sealed class CaptureBatch
        {
            public Camera Cam;
            public RenderTexture Rt;
            public string OutDir;
            public List<Texture2D> SheetTiles = new List<Texture2D>();
            public List<RenderViewMetric> Metrics = new List<RenderViewMetric>();
        }

        [MenuItem("Tools/WoterShoder/Run Lighting Reactivity Render Suite")]
        public static void RunFromCli()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string outDir = Path.Combine(Path.GetTempPath(), "woter-lighting-suite");
            RunLightingSuite(outDir, 640, underwaterCamera: false);
            RunLightingSuite(Path.Combine(outDir, "underwater"), 640, underwaterCamera: true);
            WoterRenderTestHarness.RunDefaultMenu();
        }

        public static List<RenderViewMetric> RunLightingSuite(string outputDir, int res = 512, bool underwaterCamera = false)
        {
            Directory.CreateDirectory(outputDir);
            LutBakeSettings cfg = LutBakeSettings.Default;
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            bool tempLut = false;
            if (lut == null)
            {
                lut = WoterDistortionLutBaker.CreateInMemoryLutTexture(WoterDistortionLutBaker.SynthesizePixels(cfg), cfg.Resolution);
                tempLut = true;
            }

            AmbientMode prevMode = RenderSettings.ambientMode;
            SphericalHarmonicsL2 prevProbe = RenderSettings.ambientProbe;
            CaptureBatch batch = new CaptureBatch { OutDir = outputDir };

            try
            {
                using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lut, cfg))
                {
                    RunWithCamera(rig, res, underwaterCamera, batch);
                }

                string sheetName = underwaterCamera ? "06_underwater_lighting_sheet.png" : "05_lighting_reactivity_sheet.png";
                Write2x2Sheet(Path.Combine(outputDir, sheetName), res, batch.SheetTiles);
                return batch.Metrics;
            }
            finally
            {
                RenderSettings.ambientMode = prevMode;
                RenderSettings.ambientProbe = prevProbe;
                foreach (Texture2D t in batch.SheetTiles)
                {
                    if (t != null) Object.DestroyImmediate(t);
                }

                if (tempLut && lut != null) Object.DestroyImmediate(lut);
            }
        }

        private static void RunWithCamera(WoterTestSceneRig rig, int res, bool underwaterCamera, CaptureBatch batch)
        {
            GameObject camGo = new GameObject("__WoterLightTestCam__");
            batch.Cam = camGo.AddComponent<Camera>();
            batch.Cam.clearFlags = CameraClearFlags.Skybox;
            if (underwaterCamera)
            {
                batch.Cam.fieldOfView = 108.0f;
                batch.Cam.transform.position = new Vector3(0.0f, -1.55f, 0.0f);
                batch.Cam.transform.LookAt(new Vector3(0.0f, 4.0f, 0.25f), Vector3.up);
            }
            else
            {
                batch.Cam.fieldOfView = 54.0f;
                batch.Cam.transform.position = new Vector3(-1.2f, 1.85f, -5.2f);
                batch.Cam.transform.LookAt(new Vector3(0.8f, -0.4f, 6.5f), Vector3.up);
            }

            batch.Rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };

            try
            {
                CaptureRealtimeAndBakedModes(rig, batch);
            }
            finally
            {
                batch.Cam.targetTexture = null;
                batch.Rt.Release();
                Object.DestroyImmediate(batch.Rt);
                Object.DestroyImmediate(camGo);
            }
        }

        private static void CaptureRealtimeAndBakedModes(WoterTestSceneRig rig, CaptureBatch batch)
        {
            ConfigureLight(rig.SunLight, Quaternion.Euler(62.0f, 175.0f, 0.0f), new Color(1.0f, 0.98f, 0.94f), 1.25f);
            CaptureMode(batch, "01_noon_high_sun", includeInSheet: true);

            ConfigureLight(rig.SunLight, Quaternion.Euler(12.0f, 202.0f, 0.0f), new Color(1.0f, 0.52f, 0.20f), 1.35f);
            CaptureMode(batch, "02_golden_sunset_rotated", includeInSheet: true);

            ConfigureLight(rig.SunLight, Quaternion.Euler(-28.0f, 40.0f, 0.0f), new Color(0.12f, 0.18f, 0.30f), 0.10f);
            CaptureMode(batch, "00_night_baseline", includeInSheet: false);

            GameObject secondSunGo = new GameObject("AddedSecondSun");
            secondSunGo.transform.SetParent(rig.Root.transform, false);
            Light secondSun = secondSunGo.AddComponent<Light>();
            secondSun.type = LightType.Directional;
            ConfigureLight(secondSun, Quaternion.Euler(26.0f, 188.0f, 0.0f), new Color(1.0f, 0.86f, 0.60f), 1.25f);
            CaptureMode(batch, "03_added_second_sun_forwardadd", includeInSheet: true);
            secondSun.enabled = false;

            rig.SunLight.enabled = false;
            ConfigureBakedDirectionalProbe();
            CaptureMode(batch, "04_pure_baked_sh_probe", includeInSheet: true);
        }

        private static void CaptureMode(CaptureBatch batch, string name, bool includeInSheet)
        {
            string pngPath = Path.Combine(batch.OutDir, name + ".png");
            batch.Cam.targetTexture = batch.Rt;
            batch.Cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = batch.Rt;
            Texture2D tex = new Texture2D(batch.Rt.width, batch.Rt.height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, batch.Rt.width, batch.Rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            batch.Metrics.Add(RenderFrameMetricsAnalyzer.Analyze(name, pngPath, tex));
            if (includeInSheet)
            {
                batch.SheetTiles.Add(tex);
            }
            else
            {
                Object.DestroyImmediate(tex);
            }
        }

        private static void ConfigureLight(Light light, Quaternion rot, Color col, float intensity)
        {
            light.enabled = true;
            light.transform.rotation = rot;
            light.color = col;
            light.intensity = intensity;
        }

        private static void ConfigureBakedDirectionalProbe()
        {
            RenderSettings.ambientMode = AmbientMode.Custom;
            SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.16f, 0.28f, 0.40f));
            Vector3 bakedDir = new Vector3(0.25f, 0.72f, 0.65f).normalized;
            sh.AddDirectionalLight(bakedDir, new Color(0.95f, 0.92f, 0.82f), 0.95f);
            RenderSettings.ambientProbe = sh;
        }

        private static void Write2x2Sheet(string sheetPath, int tileRes, List<Texture2D> tiles)
        {
            if (tiles.Count < 4) return;
            Texture2D sheet = new Texture2D(tileRes * 2, tileRes * 2, TextureFormat.RGBA32, false, false);
            try
            {
                sheet.SetPixels(0, tileRes, tileRes, tileRes, tiles[0].GetPixels());
                sheet.SetPixels(tileRes, tileRes, tileRes, tileRes, tiles[1].GetPixels());
                sheet.SetPixels(0, 0, tileRes, tileRes, tiles[2].GetPixels());
                sheet.SetPixels(tileRes, 0, tileRes, tileRes, tiles[3].GetPixels());
                sheet.Apply();
                File.WriteAllBytes(sheetPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }
    }
}
