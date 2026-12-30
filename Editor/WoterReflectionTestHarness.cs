using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    [Serializable]
    public sealed class ReflectionSuiteReport
    {
        public string ContactSheetPath;
        public float ProbeVsNoProbeWorldDelta;
        public float HybridVsProbesAvatarDelta;
        public float FullMirrorWorldAndAvatarDelta;
        public float TransparentGlassOverWaterDelta;
    }

    /// <summary>
    /// Verifies all three reflection pipelines (Reflection Probes, VRChat Hybrid Probes + Avatar Mirror,
    /// and VRChat Full Planar Mirror Alone) plus semi-transparent objects reflected in and sorted over water.
    /// </summary>
    public static class WoterReflectionTestHarness
    {
        private sealed class CaptureSession
        {
            public WoterTestSceneRig Rig;
            public Camera Camera;
            public RenderTexture ViewRt;
            public ReflectionProbe Probe;
            public GameObject GlassForeground;
            public RenderTexture AvatarMirrorRt;
            public RenderTexture FullMirrorRt;
        }

        [MenuItem("Tools/WoterShoder/Run Reflections & Transparency Render Suite")]
        public static void RunFromCli()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string outDir = Path.Combine(Path.GetTempPath(), "woter-reflection-suite");
            RunReflectionSuite(outDir, 640);
        }

        public static ReflectionSuiteReport RunReflectionSuite(string outputDir, int viewRes = 256)
        {
            Directory.CreateDirectory(outputDir);
            LutBakeSettings cfg = LutBakeSettings.Default;
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            bool ownsLut = false;
            if (lut == null)
            {
                lut = WoterDistortionLutBaker.CreateInMemoryLutTexture(WoterDistortionLutBaker.SynthesizePixels(cfg), cfg.Resolution);
                ownsLut = true;
            }

            List<Texture2D> tiles = new List<Texture2D>();
            try
            {
                using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lut, cfg))
                {
                    ReflectionSuiteReport report = ExecuteInTank(rig, outputDir, viewRes, tiles);
                    File.WriteAllText(Path.Combine(outputDir, "reflection_report.json"), JsonUtility.ToJson(report, true));
                    return report;
                }
            }
            finally
            {
                foreach (Texture2D t in tiles)
                {
                    if (t != null) UnityEngine.Object.DestroyImmediate(t);
                }

                if (ownsLut && lut != null) UnityEngine.Object.DestroyImmediate(lut);
            }
        }

        private static ReflectionSuiteReport ExecuteInTank(
            WoterTestSceneRig rig,
            string outDir,
            int res,
            List<Texture2D> tiles)
        {
            DefaultReflectionMode prevReflMode = RenderSettings.defaultReflectionMode;
            Texture prevCustomRefl = RenderSettings.customReflectionTexture;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;

            GameObject camGo = CreateGrazingReflectionCamera();
            Camera cam = camGo.GetComponent<Camera>();
            RenderTexture viewRt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };

            CaptureSession session = PrepareCaptureSession(rig, cam, viewRt, out Texture2D noProbeBaseline);
            try
            {
                return CaptureFourModesAndMetrics(session, noProbeBaseline, outDir, tiles);
            }
            finally
            {
                RenderSettings.defaultReflectionMode = prevReflMode;
                RenderSettings.customReflectionTexture = prevCustomRefl;
                UnityEngine.Object.DestroyImmediate(noProbeBaseline);
                cam.targetTexture = null;
                viewRt.Release();
                UnityEngine.Object.DestroyImmediate(viewRt);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static CaptureSession PrepareCaptureSession(
            WoterTestSceneRig rig,
            Camera cam,
            RenderTexture viewRt,
            out Texture2D noProbeBaseline)
        {
            GameObject glassForeground = PopulateReflectionAndTransparentProps(rig);
            GameObject waterGo = rig.Root.transform.Find("WaterSurface").gameObject;
            waterGo.layer = PlanarReflectionMath.WaterLayer;

            glassForeground.SetActive(false);
            WoterVrcMirrorConfigurator.SetReflectionMode(rig.WaterMaterial, WoterReflectionMode.Probes);
            noProbeBaseline = WoterPlanarMirrorSimulator.CaptureCameraFrame(cam, viewRt);

            ReflectionProbe probe = WoterVrcMirrorConfigurator.EnsureBoxProjectedProbe(waterGo);
            probe.transform.SetParent(rig.Root.transform, true);
            Cubemap bakedCube = WoterPlanarMirrorSimulator.BakeSynchronousProbeCubemap(probe, 128);
            rig.TrackAsset(bakedCube);
            RenderSettings.customReflectionTexture = bakedCube;

            RenderTexture avatarRt = WoterPlanarMirrorSimulator.RenderPlanarMirrorTexture(
                cam, 0.0f, PlanarReflectionMath.ComputeAvatarOnlyLayerMask(), transparentAvatarClear: true);
            RenderTexture fullRt = WoterPlanarMirrorSimulator.RenderPlanarMirrorTexture(
                cam, 0.0f, PlanarReflectionMath.ComputeFullMirrorLayerMask(), transparentAvatarClear: false);
            rig.TrackAsset(avatarRt);
            rig.TrackAsset(fullRt);

            return new CaptureSession
            {
                Rig = rig,
                Camera = cam,
                ViewRt = viewRt,
                Probe = probe,
                GlassForeground = glassForeground,
                AvatarMirrorRt = avatarRt,
                FullMirrorRt = fullRt
            };
        }

        private static ReflectionSuiteReport CaptureFourModesAndMetrics(
            CaptureSession s,
            Texture2D noProbeBaseline,
            string outDir,
            List<Texture2D> tiles)
        {
            Material waterMat = s.Rig.WaterMaterial;
            waterMat.SetTexture("_ReflectionTex0", null);
            WoterVrcMirrorConfigurator.SetReflectionMode(waterMat, WoterReflectionMode.Probes);
            Texture2D probesFrame = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(probesFrame);

            WoterVrcMirrorConfigurator.SetReflectionMode(waterMat, WoterReflectionMode.AvatarMirrorAndProbes);
            waterMat.SetTexture("_ReflectionTex0", s.AvatarMirrorRt);
            Texture2D hybridFrame = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(hybridFrame);

            Texture activeCube = RenderSettings.customReflectionTexture;
            s.Probe.enabled = false;
            RenderSettings.customReflectionTexture = null;
            WoterVrcMirrorConfigurator.SetReflectionMode(waterMat, WoterReflectionMode.FullMirror);
            waterMat.SetTexture("_ReflectionTex0", s.FullMirrorRt);
            Texture2D fullMirrorFrame = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(fullMirrorFrame);

            s.Probe.enabled = true;
            RenderSettings.customReflectionTexture = activeCube;
            WoterVrcMirrorConfigurator.SetReflectionMode(waterMat, WoterReflectionMode.AvatarMirrorAndProbes);
            waterMat.SetTexture("_ReflectionTex0", s.AvatarMirrorRt);
            s.GlassForeground.SetActive(true);
            Texture2D transparentOverWaterFrame = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(transparentOverWaterFrame);

            string sheetPath = Path.Combine(outDir, "08_reflections_modes_2x2.png");
            LutDiagnosticSheetRenderer.Write2x2TileSheet(sheetPath, s.ViewRt.width, tiles);

            return new ReflectionSuiteReport
            {
                ContactSheetPath = sheetPath,
                ProbeVsNoProbeWorldDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(noProbeBaseline, probesFrame),
                HybridVsProbesAvatarDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(probesFrame, hybridFrame),
                FullMirrorWorldAndAvatarDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(noProbeBaseline, fullMirrorFrame),
                TransparentGlassOverWaterDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(hybridFrame, transparentOverWaterFrame)
            };
        }

        private static GameObject PopulateReflectionAndTransparentProps(WoterTestSceneRig rig)
        {
            Material goldEnvMat = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.98f, 0.58f, 0.12f, 1.0f));
            Material avatarBodyMat = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.95f, 0.14f, 0.55f, 1.0f));
            Material avatarVisorMat = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.15f, 0.95f, 1.00f, 0.48f));
            Material glassPaneMat = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(1.00f, 0.82f, 0.20f, 0.46f));
            rig.TrackAsset(goldEnvMat);
            rig.TrackAsset(avatarBodyMat);
            rig.TrackAsset(avatarVisorMat);
            rig.TrackAsset(glassPaneMat);

            SpawnBlock(rig.Root.transform, "WorldGoldArch", new Bounds(new Vector3(1.85f, 1.65f, 4.8f), new Vector3(1.7f, 3.3f, 0.8f)), goldEnvMat);
            GameObject body = SpawnBlock(rig.Root.transform, "VrcAvatarBody", new Bounds(new Vector3(-1.75f, 1.35f, 4.5f), new Vector3(1.0f, 2.7f, 0.7f)), avatarBodyMat);
            body.layer = PlanarReflectionMath.VrcPlayerLayer;
            GameObject visor = SpawnBlock(rig.Root.transform, "VrcAvatarTransparentVisor", new Bounds(new Vector3(-1.75f, 1.55f, 3.85f), new Vector3(1.5f, 1.4f, 0.12f)), avatarVisorMat);
            visor.layer = PlanarReflectionMath.VrcPlayerLayer;
            return SpawnBlock(rig.Root.transform, "AboveWaterTransparentGlass", new Bounds(new Vector3(0.0f, 0.38f, -1.6f), new Vector3(1.8f, 0.75f, 0.08f)), glassPaneMat);
        }

        private static GameObject SpawnBlock(Transform parent, string name, Bounds box, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = box.center;
            go.transform.localScale = box.size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateGrazingReflectionCamera()
        {
            GameObject camGo = new GameObject("__WoterReflCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 56.0f;
            cam.transform.position = new Vector3(0.0f, 0.85f, -4.4f);
            cam.transform.LookAt(new Vector3(0.0f, 0.15f, 4.5f), Vector3.up);
            return camGo;
        }
    }
}
