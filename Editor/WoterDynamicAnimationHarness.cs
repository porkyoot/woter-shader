using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    [Serializable]
    public sealed class DynamicAnimationReport
    {
        public string TimelapseSheetPath;
        public float MeanFrameDelta;
        public float MaxLuminanceDrift;
        public float ShallowVsDeepDelta;
        public float WindlessAnimatedDelta;
        public float DisabledAnimationDelta;
    }

    /// <summary>
    /// Steps _AnimTimeOffset across multiple timestamps on the dispersive multi-octave animated
    /// 512x512 FFT LUT water and caustic floor shaders, rendering a 4-frame time-lapse and verifying
    /// smooth temporal evolution, energy stability, and finite-depth dispersion physics.
    /// </summary>
    public static class WoterDynamicAnimationHarness
    {
        [MenuItem("Tools/WoterShoder/Run Dispersive Animation Render Suite")]
        public static void RunFromCli()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string outDir = Path.Combine(Path.GetTempPath(), "woter-dynamic-suite");
            RunAnimationSuite(outDir, 640);
            WoterRenderTestHarness.RunDefaultMenu();
        }

        public static DynamicAnimationReport RunAnimationSuite(string outputDir, int viewRes = 512)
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

            List<Texture2D> frames = new List<Texture2D>();
            try
            {
                using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lut, cfg))
                {
                    return ExecuteSuiteInTank(rig, outputDir, viewRes, frames);
                }
            }
            finally
            {
                foreach (Texture2D f in frames)
                {
                    if (f != null) UnityEngine.Object.DestroyImmediate(f);
                }

                if (ownsLut && lut != null) UnityEngine.Object.DestroyImmediate(lut);
            }
        }

        private static DynamicAnimationReport ExecuteSuiteInTank(
            WoterTestSceneRig rig,
            string outputDir,
            int viewRes,
            List<Texture2D> frames)
        {
            CapturePoolTimelapse(rig, viewRes, outputDir, frames);
            float shallowVsDeep = MeasureTwoStateProbeDelta(
                rig,
                viewRes,
                () => SetSimulationTimestamp(rig, 1.5f, basinDepth: 0.12f),
                () => SetSimulationTimestamp(rig, 1.5f, basinDepth: 8.0f));
            float windlessDelta = MeasureTwoStateProbeDelta(
                rig,
                viewRes,
                () =>
                {
                    rig.WaterMaterial.SetFloat("_EnableWind", 0.0f);
                    rig.FloorMaterial.SetFloat("_EnableWind", 0.0f);
                    SetSimulationTimestamp(rig, 0.0f, basinDepth: 2.25f);
                },
                () => SetSimulationTimestamp(rig, 1.25f, basinDepth: 2.25f));
            float disabledDelta = MeasureTwoStateProbeDelta(
                rig,
                viewRes,
                () =>
                {
                    WoterMaterialSyncService.SetAnimationEnabled(rig.WaterMaterial, false);
                    WoterMaterialSyncService.SetAnimationEnabled(rig.FloorMaterial, false);
                    SetSimulationTimestamp(rig, 0.0f, basinDepth: 2.25f);
                },
                () => SetSimulationTimestamp(rig, 1.85f, basinDepth: 2.25f));

            string sheetPath = Path.Combine(outputDir, "02_dynamic_timelapse_2x2.png");
            LutDiagnosticSheetRenderer.Write2x2TileSheet(sheetPath, viewRes, frames);

            DynamicAnimationReport report = ComputeTemporalReport(sheetPath, shallowVsDeep, disabledDelta, frames);
            report.WindlessAnimatedDelta = windlessDelta;
            File.WriteAllText(Path.Combine(outputDir, "dynamic_report.json"), JsonUtility.ToJson(report, true));
            return report;
        }

        private static void CapturePoolTimelapse(
            WoterTestSceneRig rig,
            int res,
            string outDir,
            List<Texture2D> frames)
        {
            GameObject camGo = CreateAnimCamera();
            Camera cam = camGo.GetComponent<Camera>();
            RenderTexture rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };

            float[] timestamps = { 0.0f, 0.85f, 1.70f, 2.55f };
            try
            {
                for (int i = 0; i < timestamps.Length; i++)
                {
                    SetSimulationTimestamp(rig, timestamps[i], basinDepth: 2.25f);
                    Texture2D tex = WoterPlanarMirrorSimulator.CaptureCameraFrame(cam, rt);
                    File.WriteAllBytes(Path.Combine(outDir, $"frame_{i:00}_t{timestamps[i]:F2}.png"), tex.EncodeToPNG());
                    frames.Add(tex);
                }
            }
            finally
            {
                SetSimulationTimestamp(rig, 0.0f, basinDepth: 2.25f);
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static float MeasureTwoStateProbeDelta(
            WoterTestSceneRig rig,
            int res,
            Action configureFirst,
            Action configureSecond)
        {
            int probeRes = Mathf.Min(res, 128);
            GameObject camGo = CreateAnimCamera();
            Camera cam = camGo.GetComponent<Camera>();
            RenderTexture rt = new RenderTexture(probeRes, probeRes, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                configureFirst();
                Texture2D first = WoterPlanarMirrorSimulator.CaptureCameraFrame(cam, rt);
                configureSecond();
                Texture2D second = WoterPlanarMirrorSimulator.CaptureCameraFrame(cam, rt);
                try
                {
                    return WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(first, second);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(first);
                    UnityEngine.Object.DestroyImmediate(second);
                }
            }
            finally
            {
                rig.WaterMaterial.SetFloat("_EnableWind", 1.0f);
                rig.FloorMaterial.SetFloat("_EnableWind", 1.0f);
                WoterMaterialSyncService.SetAnimationEnabled(rig.WaterMaterial, true);
                WoterMaterialSyncService.SetAnimationEnabled(rig.FloorMaterial, true);
                SetSimulationTimestamp(rig, 0.0f, basinDepth: 2.25f);
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static GameObject CreateAnimCamera()
        {
            GameObject camGo = new GameObject("__WoterAnimCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 52.0f;
            cam.transform.position = new Vector3(-0.8f, 2.4f, -4.8f);
            cam.transform.LookAt(new Vector3(0.4f, -0.5f, 3.8f), Vector3.up);
            return camGo;
        }

        private static void SetSimulationTimestamp(WoterTestSceneRig rig, float timeSec, float basinDepth)
        {
            rig.WaterMaterial.SetFloat("_WaveSpeed", 1.0f);
            rig.WaterMaterial.SetFloat("_BasinDepth", basinDepth);
            rig.WaterMaterial.SetFloat("_AnimTimeOffset", timeSec);
            rig.FloorMaterial.SetFloat("_WaveSpeed", 1.0f);
            rig.FloorMaterial.SetFloat("_BasinDepth", basinDepth);
            rig.FloorMaterial.SetFloat("_AnimTimeOffset", timeSec);
        }

        private static DynamicAnimationReport ComputeTemporalReport(
            string sheetPath,
            float shallowVsDeep,
            float disabledDelta,
            List<Texture2D> frames)
        {
            float totalDiff = 0.0f;
            float minLum = float.MaxValue;
            float maxLum = float.MinValue;

            for (int i = 0; i < frames.Count; i++)
            {
                RenderViewMetric m = RenderFrameMetricsAnalyzer.Analyze($"t{i}", sheetPath, frames[i]);
                if (m.MeanLuminance < minLum) minLum = m.MeanLuminance;
                if (m.MeanLuminance > maxLum) maxLum = m.MeanLuminance;
                if (i > 0)
                {
                    totalDiff += WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(frames[i - 1], frames[i]);
                }
            }

            return new DynamicAnimationReport
            {
                TimelapseSheetPath = sheetPath,
                MeanFrameDelta = totalDiff / Mathf.Max(frames.Count - 1, 1),
                MaxLuminanceDrift = maxLum - minLum,
                ShallowVsDeepDelta = shallowVsDeep,
                DisabledAnimationDelta = disabledDelta
            };
        }
    }
}
