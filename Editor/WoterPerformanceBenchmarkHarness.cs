using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// GPU-fenced frame-time telemetry profiler (1280x720, synchronized via 1x1 ReadPixels fence)
    /// that isolates the exact millisecond cost of each WoterShoder subsystem on real hardware.
    /// </summary>
    public static class WoterPerformanceBenchmarkHarness
    {
        private const int BenchWidth = 1280;
        private const int BenchHeight = 720;
        private const int WarmupFrames = 6;
        private const int SampleFrames = 24;

        private sealed class BenchRig
        {
            public WoterTestSceneRig Tank;
            public Camera Cam;
            public RenderTexture Rt;
            public Texture2D FenceTex;
            public GameObject WaterObj;
            public GameObject FloorObj;
            public Material PlainFloorMat;
            public GameObject PavilionRoot;
            public GameObject ProjectorBox;
            public Material ProjectorMat;
            public WoterDynamicWaveField WaveField;
        }

        [MenuItem("Tools/WoterShoder/Run GPU Telemetry Benchmark (1280x720)")]
        public static void RunFromCli()
        {
            string outDir = Path.Combine(Path.GetTempPath(), "woter-telemetry-bench");
            WoterTelemetryReport report = RunTelemetryPass(
                "Current", outDir, Path.Combine(outDir, "beauty_Current.png"));
            UnityEngine.Debug.Log("[WoterTelemetry] " + JsonUtility.ToJson(report, true));
        }

        public static WoterTelemetryReport RunTelemetryPass(string passLabel, string outputDir, string captureBeautyPath)
        {
            Directory.CreateDirectory(outputDir);
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            if (lut == null) lut = WoterDistortionLutBaker.BakeDefaultPackageLut();

            using (WoterTestSceneRig tank = WoterTestSceneBuilder.BuildOpticalTestTank(lut, LutBakeSettings.Default))
            {
                BenchRig rig = BuildBenchRig(tank, lut);
                try
                {
                    WoterTelemetryReport report = MeasureAllSubsystems(rig, passLabel);
                    if (!string.IsNullOrEmpty(captureBeautyPath))
                    {
                        CaptureBeautySnapshot(rig, captureBeautyPath);
                    }

                    File.WriteAllText(
                        Path.Combine(outputDir, $"telemetry_{passLabel}.json"),
                        JsonUtility.ToJson(report, true));
                    return report;
                }
                finally
                {
                    CleanupBenchRig(rig);
                }
            }
        }

        private static BenchRig BuildBenchRig(WoterTestSceneRig tank, Texture2D lut)
        {
            GameObject camGo = new GameObject("__WoterBenchCam__");
            camGo.transform.SetParent(tank.Root.transform, false);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 58.0f;
            cam.transform.position = new Vector3(0.0f, 1.55f, -4.2f);
            cam.transform.LookAt(new Vector3(0.0f, 0.25f, 9.5f), Vector3.up);

            Material plainFloor = new Material(Shader.Find("Standard")) { color = new Color(0.55f, 0.62f, 0.68f, 1.0f) };
            Material wallMat = new Material(Shader.Find("Standard")) { color = new Color(0.76f, 0.78f, 0.80f, 1.0f) };
            Material projMat = new Material(Shader.Find(WoterCompanionMaterialLocator.ProjectorShaderName));
            WoterProjectorPrefabBuilder.ApplyDefaultProjectorProperties(projMat, lut);
            projMat.SetFloat("_WaterSurfaceY", 0.0f);
            tank.TrackAsset(plainFloor);
            tank.TrackAsset(wallMat);
            tank.TrackAsset(projMat);

            GameObject pav = BuildPavilionAndProjector(tank.Root.transform, wallMat, projMat, out GameObject projBox);
            GameObject fieldGo = new GameObject("__BenchWaveField__");
            fieldGo.transform.SetParent(tank.Root.transform, false);
            WoterDynamicWaveField field = fieldGo.AddComponent<WoterDynamicWaveField>();
            field.Resolution = 96;
            field.DomainSizeXz = new Vector2(14.0f, 14.0f);

            RenderTexture rt = new RenderTexture(BenchWidth, BenchHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();

            return new BenchRig
            {
                Tank = tank,
                Cam = cam,
                Rt = rt,
                FenceTex = new Texture2D(1, 1, TextureFormat.RGBA32, false),
                WaterObj = tank.Root.transform.Find("WaterSurface").gameObject,
                FloorObj = tank.Root.transform.Find("PoolFloor").gameObject,
                PlainFloorMat = plainFloor,
                PavilionRoot = pav,
                ProjectorBox = projBox,
                ProjectorMat = projMat,
                WaveField = field
            };
        }

        private static GameObject BuildPavilionAndProjector(
            Transform parent, Material wallMat, Material projMat, out GameObject projBox)
        {
            GameObject pav = new GameObject("__BenchPavilion__");
            pav.transform.SetParent(parent, false);
            Vector3[] pos = { new Vector3(-5.0f, 2.0f, 8.5f), new Vector3(5.0f, 2.0f, 8.5f), new Vector3(0.0f, 2.0f, 12.8f), new Vector3(0.0f, 4.1f, 8.5f) };
            Vector3[] scl = { new Vector3(0.4f, 4.4f, 9.0f), new Vector3(0.4f, 4.4f, 9.0f), new Vector3(10.4f, 4.4f, 0.4f), new Vector3(10.4f, 0.35f, 9.0f) };
            for (int i = 0; i < pos.Length; i++)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(pav.transform, false);
                c.transform.position = pos[i];
                c.transform.localScale = scl[i];
                c.GetComponent<Renderer>().sharedMaterial = wallMat;
            }

            projBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            projBox.transform.SetParent(pav.transform, false);
            projBox.transform.position = new Vector3(0.0f, 2.1f, 8.5f);
            projBox.transform.localScale = new Vector3(10.8f, 4.6f, 9.4f);
            projBox.GetComponent<Renderer>().sharedMaterial = projMat;
            return pav;
        }

        private static WoterTelemetryReport MeasureAllSubsystems(BenchRig rig, string passLabel)
        {
            rig.Cam.depthTextureMode = DepthTextureMode.None;
            rig.WaterObj.SetActive(false);
            rig.ProjectorBox.SetActive(false);
            rig.FloorObj.GetComponent<Renderer>().sharedMaterial = rig.PlainFloorMat;
            float baseMs = TimeFramesMs(rig, stepWaves: false);

            rig.Cam.depthTextureMode = DepthTextureMode.Depth;
            float depthOnlyMs = TimeFramesMs(rig, stepWaves: false);

            rig.Cam.depthTextureMode = DepthTextureMode.None;
            rig.FloorObj.GetComponent<Renderer>().sharedMaterial = rig.Tank.FloorMaterial;
            float floorMs = TimeFramesMs(rig, stepWaves: false);

            rig.WaterObj.SetActive(true);
            float surfaceAndFloorMs = TimeFramesMs(rig, stepWaves: false);

            rig.ProjectorBox.SetActive(true);
            WoterProjectorPrefabBuilder.SetProjectorMode(rig.ProjectorMat, WoterProjectorMode.SurfaceOverlay);
            float overlayStackMs = TimeFramesMs(rig, stepWaves: false);

            rig.Cam.depthTextureMode = DepthTextureMode.Depth;
            WoterProjectorPrefabBuilder.SetProjectorMode(rig.ProjectorMat, WoterProjectorMode.DepthVolume);
            float depthStackMs = TimeFramesMs(rig, stepWaves: false);

            float fullActiveWavesMs = TimeFramesMs(rig, stepWaves: true);

            rig.Cam.depthTextureMode = DepthTextureMode.None;
            WoterProjectorPrefabBuilder.SetProjectorMode(rig.ProjectorMat, WoterProjectorMode.SurfaceOverlay);
            float noDepthActiveWavesMs = TimeFramesMs(rig, stepWaves: true);

            return new WoterTelemetryReport
            {
                PassLabel = passLabel,
                Width = BenchWidth,
                Height = BenchHeight,
                MeasuredFrames = SampleFrames,
                BaselineOpaqueMs = baseMs,
                DepthPrepassDeltaMs = depthOnlyMs - baseMs,
                CausticFloorDeltaMs = floorMs - baseMs,
                WaterSurfaceDeltaMs = surfaceAndFloorMs - floorMs,
                IndoorProjectorOverlayDeltaMs = overlayStackMs - surfaceAndFloorMs,
                IndoorProjectorDepthDeltaMs = depthStackMs - surfaceAndFloorMs,
                DynamicWaveActiveDeltaMs = fullActiveWavesMs - depthStackMs,
                FullStackTotalMs = fullActiveWavesMs,
                FullStackNoDepthTotalMs = noDepthActiveWavesMs
            };
        }

        private static float TimeFramesMs(BenchRig rig, bool stepWaves)
        {
            rig.Cam.targetTexture = rig.Rt;
            for (int w = 0; w < WarmupFrames; w++) RenderSingleBenchFrame(rig, stepWaves, w);

            Stopwatch sw = Stopwatch.StartNew();
            for (int s = 0; s < SampleFrames; s++) RenderSingleBenchFrame(rig, stepWaves, s);
            sw.Stop();
            return (float)(sw.Elapsed.TotalMilliseconds / SampleFrames);
        }

        private static void RenderSingleBenchFrame(BenchRig rig, bool stepWaves, int frameIdx)
        {
            if (stepWaves)
            {
                float t = (frameIdx % 20) * 0.04f;
                rig.WaveField.QueueWakeSegment(new SweptWakeSegment
                {
                    PrevUv = new Vector2(0.15f + t, 0.45f),
                    CurrUv = new Vector2(0.19f + t, 0.47f),
                    RadiusUv = 0.04f,
                    Strength = 0.25f,
                    BowBias = 1.25f
                });
                rig.WaveField.StepSimulation(WoterDynamicWaveField.FixedStepSeconds);
            }

            rig.Cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rig.Rt;
            // 1x1 ReadPixels acts as a strict GPU completion fence so Stopwatch measures true GPU+CPU frame time.
            rig.FenceTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, recalculateMipMaps: false);
            RenderTexture.active = prev;
        }

        private static void CaptureBeautySnapshot(BenchRig rig, string outPath)
        {
            rig.WaterObj.SetActive(true);
            rig.ProjectorBox.SetActive(true);
            rig.Cam.depthTextureMode = DepthTextureMode.Depth;
            WoterProjectorPrefabBuilder.SetProjectorMode(rig.ProjectorMat, WoterProjectorMode.DepthVolume);
            RenderSingleBenchFrame(rig, stepWaves: true, frameIdx: 8);

            Texture2D tex = WoterPlanarMirrorSimulator.CaptureCameraFrame(rig.Cam, rig.Rt);
            try { File.WriteAllBytes(outPath, tex.EncodeToPNG()); }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        private static void CleanupBenchRig(BenchRig rig)
        {
            rig.Cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rig.FenceTex);
            rig.Rt.Release();
            UnityEngine.Object.DestroyImmediate(rig.Rt);
        }
    }
}
