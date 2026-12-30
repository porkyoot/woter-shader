using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Multi-angle, multi-situation GPU render harness verifying directional Fresnel transmittance,
    /// grazing reflections, solar slope glints, underwater caustics, and underwater Snell's Window TIR.
    /// </summary>
    public static class WoterRenderTestHarness
    {
        private readonly struct CameraSpec
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly Vector3 LookTarget;
            public readonly float FovDegrees;

            public CameraSpec(string name, Vector3 pos, Vector3 target, float fov)
            {
                Name = name;
                Position = pos;
                LookTarget = target;
                FovDegrees = fov;
            }
        }

        [MenuItem("Tools/WoterShoder/Run Multi-Angle Render Suite")]
        public static void RunDefaultMenu()
        {
            string outDir = Environment.GetEnvironmentVariable("WOTER_RENDER_OUT_DIR");
            if (string.IsNullOrEmpty(outDir))
            {
                outDir = Path.Combine(Path.GetTempPath(), "woter-render-suite");
            }

            RunSuite(outDir, 768);
        }

        public static void BakeAndRenderFromCli()
        {
            WoterDistortionLutBaker.BakeDefaultPackageLut();
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            AssetDatabase.SaveAssets();
            RunDefaultMenu();
        }

        public static WoterRenderSuiteReport RunSuite(string outputDir, int resolution = 768)
        {
            Directory.CreateDirectory(outputDir);
            LutBakeSettings cfg = LutBakeSettings.Default;
            Color32[] pixels = WoterDistortionLutBaker.SynthesizePixels(cfg);

            string lutAssetPath = WoterDistortionLutBaker.ResolveDefaultLutAssetPath();
            Texture2D lutTex = AssetDatabase.LoadAssetAtPath<Texture2D>(lutAssetPath);
            bool ownsTempLut = false;
            if (lutTex == null)
            {
                lutTex = WoterDistortionLutBaker.CreateInMemoryLutTexture(pixels, cfg.Resolution);
                ownsTempLut = true;
            }

            try
            {
                return RenderAllSituations(outputDir, resolution, cfg, new Tuple<Color32[], Texture2D>(pixels, lutTex));
            }
            finally
            {
                if (ownsTempLut && lutTex != null)
                {
                    UnityEngine.Object.DestroyImmediate(lutTex);
                }
            }
        }

        private static WoterRenderSuiteReport RenderAllSituations(
            string outputDir,
            int res,
            LutBakeSettings cfg,
            Tuple<Color32[], Texture2D> lutData)
        {
            WoterRenderSuiteReport report = new WoterRenderSuiteReport { OutputDirectory = outputDir };
            string diagPath = Path.Combine(outputDir, "00_lut_diagnostic_sheet.png");
            File.WriteAllBytes(diagPath, LutDiagnosticSheetRenderer.RenderPng(lutData.Item1, cfg));
            report.LutDiagnosticSheetPath = diagPath;

            CameraSpec[] specs = BuildCameraSpecs();
            List<Texture2D> renderedTiles = new List<Texture2D>();

            using (WoterTestSceneRig _ = WoterTestSceneBuilder.BuildOpticalTestTank(lutData.Item2, cfg))
            {
                GameObject camGo = CreateTestCamera();
                Camera cam = camGo.GetComponent<Camera>();
                RenderTexture rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    antiAliasing = 4
                };

                try
                {
                    for (int i = 0; i < specs.Length; i++)
                    {
                        Texture2D frame = CaptureSingleView(cam, rt, specs[i]);
                        renderedTiles.Add(frame);
                        string path = Path.Combine(outputDir, $"{i + 1:00}_{specs[i].Name}.png");
                        File.WriteAllBytes(path, frame.EncodeToPNG());
                        report.Views.Add(RenderFrameMetricsAnalyzer.Analyze(specs[i].Name, path, frame));
                    }

                    report.ContactSheetPath = Write3x2ContactSheet(outputDir, res, renderedTiles);
                }
                finally
                {
                    cam.targetTexture = null;
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(camGo);
                    foreach (Texture2D t in renderedTiles)
                    {
                        if (t != null) UnityEngine.Object.DestroyImmediate(t);
                    }
                }
            }

            File.WriteAllText(Path.Combine(outputDir, "render_report.json"), JsonUtility.ToJson(report, true));
            return report;
        }

        private static CameraSpec[] BuildCameraSpecs()
        {
            return new[]
            {
                new CameraSpec("nadir_looking_down", new Vector3(0.0f, 4.2f, -0.3f), new Vector3(0.0f, -2.2f, 0.2f), 52.0f),
                new CameraSpec("oblique_pool_overview", new Vector3(0.0f, 3.4f, -4.6f), new Vector3(0.0f, -0.6f, 2.5f), 52.0f),
                new CameraSpec("grazing_looking_out", new Vector3(2.4f, 0.55f, -6.5f), new Vector3(0.4f, 0.10f, -24.0f), 48.0f),
                new CameraSpec("solar_glint_backlit", new Vector3(-1.2f, 1.10f, -5.5f), new Vector3(1.6f, 0.65f, 14.0f), 54.0f),
                new CameraSpec("underwater_snells_window", new Vector3(0.0f, -1.55f, 0.0f), new Vector3(0.0f, 4.0f, 0.25f), 108.0f),
                new CameraSpec("underwater_caustic_floor", new Vector3(0.0f, -0.65f, -2.2f), new Vector3(0.2f, -2.2f, 1.4f), 50.0f)
            };
        }

        private static GameObject CreateTestCamera()
        {
            GameObject camGo = new GameObject("__WoterRenderTestCamera__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.05f, 0.18f, 0.28f, 1.0f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 250.0f;
            return camGo;
        }

        private static Texture2D CaptureSingleView(Camera cam, RenderTexture rt, CameraSpec spec)
        {
            cam.transform.position = spec.Position;
            cam.transform.LookAt(spec.LookTarget, Vector3.up);
            cam.fieldOfView = spec.FovDegrees;
            bool submergedLookingDown = spec.Position.y < 0.0f && spec.LookTarget.y < 0.0f;
            cam.clearFlags = submergedLookingDown ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.04f, 0.24f, 0.38f, 1.0f);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        private static string Write3x2ContactSheet(string outputDir, int tileRes, List<Texture2D> tiles)
        {
            Texture2D sheet = new Texture2D(tileRes * 3, tileRes * 2, TextureFormat.RGBA32, false, false);
            try
            {
                for (int i = 0; i < tiles.Count && i < 6; i++)
                {
                    int col = i % 3;
                    int row = 1 - (i / 3);
                    sheet.SetPixels(col * tileRes, row * tileRes, tileRes, tileRes, tiles[i].GetPixels());
                }

                sheet.Apply();
                string path = Path.Combine(outputDir, "07_situations_contact_sheet.png");
                File.WriteAllBytes(path, sheet.EncodeToPNG());
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }
    }
}
