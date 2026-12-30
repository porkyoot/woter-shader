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
                float shallowVsDeep;
                float disabledDelta;
                using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lut, cfg))
                {
                    CapturePoolTimelapse(rig, viewRes, outputDir, frames);
                    shallowVsDeep = MeasureTwoStateProbeDelta(
                        rig,
                        viewRes,
                        () => SetSimulationTimestamp(rig, 1.5f, basinDepth: 0.12f),
                        () => SetSimulationTimestamp(rig, 1.5f, basinDepth: 8.0f));
                    disabledDelta = MeasureTwoStateProbeDelta(
                        rig,
                        viewRes,
                        () =>
                        {
                            WoterMaterialSyncService.SetAnimationEnabled(rig.WaterMaterial, false);
                            WoterMaterialSyncService.SetAnimationEnabled(rig.FloorMaterial, false);
                            SetSimulationTimestamp(rig, 0.0f, basinDepth: 2.25f);
                        },
                        () => SetSimulationTimestamp(rig, 1.85f, basinDepth: 2.25f));
                }

                string sheetPath = Path.Combine(outputDir, "02_dynamic_timelapse_2x2.png");
                LutDiagnosticSheetRenderer.Write2x2TileSheet(sheetPath, viewRes, frames);

                DynamicAnimationReport report = ComputeTemporalReport(sheetPath, shallowVsDeep, disabledDelta, frames);
                File.WriteAllText(Path.Combine(outputDir, "dynamic_report.json"), JsonUtility.ToJson(report, true));
                return report;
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
                    Texture2D tex = CaptureSingleFrame(cam, rt);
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
                Texture2D first = CaptureSingleFrame(cam, rt);
                configureSecond();
                Texture2D second = CaptureSingleFrame(cam, rt);
                try
                {
                    return ComputeMeanAbsPixelDelta(first.GetPixels32(), second.GetPixels32());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(first);
                    UnityEngine.Object.DestroyImmediate(second);
                }
            }
            finally
            {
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

        private static Texture2D CaptureSingleFrame(Camera cam, RenderTexture rt)
        {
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
                    totalDiff += ComputeMeanAbsPixelDelta(frames[i - 1].GetPixels32(), frames[i].GetPixels32());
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

        private static float ComputeMeanAbsPixelDelta(Color32[] a, Color32[] b)
        {
            double sum = 0.0;
            for (int i = 0; i < a.Length; i++)
            {
                sum += (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b)) / (3.0 * 255.0);
            }

            return (float)(sum / a.Length);
        }
    }
}
