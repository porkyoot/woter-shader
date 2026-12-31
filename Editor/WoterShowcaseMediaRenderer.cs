using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    public struct ShowcaseSequenceReport
    {
        public string FirstFramePath;
        public string LastFramePath;
        public int FrameCount;
        public float MeanMotionDelta;
    }

    /// <summary>
    /// Renders high-frame-count widescreen GPU PNG sequences for the README wave and dynamic wake showcase GIFs.
    /// Reuses a single offscreen Camera, RenderTexture, and Texture2D across the entire sequence for fast batch captures.
    /// </summary>
    public static class WoterShowcaseMediaRenderer
    {
        public const int DefaultWidth = 512;
        public const int DefaultHeight = 320;
        public const int DefaultWaveFrames = 60;
        public const int DefaultWakeFrames = 60;

        [MenuItem("Tools/WoterShoder/Render High-FPS Showcase GIF Frames")]
        public static void RenderShowcaseFramesFromCli()
        {
            string baseDir = Path.Combine(Path.GetTempPath(), "woter-showcase-frames");
            Texture2D lut = LoadOrBakeDefaultLut();
            RenderDispersiveWaveSequence(lut, Path.Combine(baseDir, "waves"), DefaultWaveFrames);
            RenderDynamicWakeLoopSequence(lut, Path.Combine(baseDir, "wakes"), DefaultWakeFrames);
        }

        public static ShowcaseSequenceReport RenderDispersiveWaveSequence(
            Texture2D lutTexture, string outDir, int frameCount)
        {
            Directory.CreateDirectory(outDir);
            using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lutTexture, LutBakeSettings.Default))
            {
                ConfigureDispersiveWaveScene(rig);
                return CaptureWaveFrames(rig, outDir, frameCount);
            }
        }

        public static ShowcaseSequenceReport RenderDynamicWakeLoopSequence(
            Texture2D lutTexture, string outDir, int frameCount)
        {
            Directory.CreateDirectory(outDir);
            using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lutTexture, LutBakeSettings.Default))
            {
                WoterDynamicWaveField field = ConfigureDynamicWakeScene(rig, out GameObject buoy);
                return CaptureWakeLoopFrames(field, buoy, outDir, frameCount);
            }
        }

        private static Texture2D LoadOrBakeDefaultLut()
        {
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(
                WoterDistortionLutBaker.ResolveDefaultLutAssetPath());
            return lut != null ? lut : WoterDistortionLutBaker.BakeDefaultPackageLut();
        }

        private static void ConfigureDispersiveWaveScene(WoterTestSceneRig rig)
        {
            rig.SunLight.transform.rotation = Quaternion.Euler(32.0f, 186.0f, 0.0f);
            rig.SunLight.color = new Color(1.0f, 0.96f, 0.88f, 1.0f);
            rig.SunLight.intensity = 1.32f;

            WoterMaterialSyncService.SetKeywordToggleEnabled(
                rig.WaterMaterial, WoterMaterialSyncService.EnableAnimationProp, WoterMaterialSyncService.AnimationKeyword, true);
            rig.WaterMaterial.SetFloat("_EnableWind", 1.0f);
            rig.WaterMaterial.SetFloat("_WaveSpeed", 1.45f);
            rig.WaterMaterial.SetFloat("_RippleStrength", 1.15f);
            rig.WaterMaterial.SetFloat("_SunGlintIntensity", 0.98f);
            rig.WaterMaterial.SetFloat("_OrbitalWarp", 1.15f);
            WoterMaterialSyncService.SyncSharedSettings(rig.WaterMaterial, rig.FloorMaterial);
        }

        private static WoterDynamicWaveField ConfigureDynamicWakeScene(WoterTestSceneRig rig, out GameObject buoy)
        {
            rig.SunLight.transform.rotation = Quaternion.Euler(38.0f, 188.0f, 0.0f);
            rig.SunLight.intensity = 1.28f;
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                rig.WaterMaterial, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                rig.FloorMaterial, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            rig.WaterMaterial.SetFloat("_DynamicWaveStrength", 2.05f);
            rig.WaterMaterial.SetFloat("_DynamicVertexHeight", 0.17f);
            rig.WaterMaterial.SetFloat("_RippleStrength", 0.36f);
            rig.FloorMaterial.SetFloat("_DynamicWaveStrength", 2.05f);
            rig.FloorMaterial.SetFloat("_RippleStrength", 0.48f);

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "PoolCopingWall";
            wall.transform.SetParent(rig.Root.transform, false);
            wall.transform.position = new Vector3(6.15f, -0.35f, 0.0f);
            wall.transform.localScale = new Vector3(0.45f, 1.5f, 12.6f);
            Material wallMat = new Material(Shader.Find("Standard")) { color = new Color(0.84f, 0.85f, 0.87f, 1.0f) };
            rig.TrackAsset(wallMat);
            wall.GetComponent<Renderer>().sharedMaterial = wallMat;

            GameObject fieldGo = new GameObject("__ShowcaseWaveField__");
            fieldGo.transform.SetParent(rig.Root.transform, false);
            WoterDynamicWaveField field = fieldGo.AddComponent<WoterDynamicWaveField>();
            field.Resolution = 96;
            field.DomainSizeXz = new Vector2(12.0f, 12.0f);
            field.WaveParams = DynamicWaveParams.Default;

            buoy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            buoy.name = "ShowcaseBuoy";
            buoy.transform.SetParent(rig.Root.transform, false);
            buoy.transform.localScale = new Vector3(0.85f, 0.55f, 0.85f);
            Material buoyMat = new Material(Shader.Find("Standard")) { color = new Color(0.99f, 0.43f, 0.12f, 1.0f) };
            rig.TrackAsset(buoyMat);
            buoy.GetComponent<Renderer>().sharedMaterial = buoyMat;
            return field;
        }

        private static ShowcaseSequenceReport CaptureWaveFrames(WoterTestSceneRig rig, string outDir, int frameCount)
        {
            return RunCameraCaptureLoop(
                new Vector3(0.0f, 2.35f, -5.8f),
                new Vector3(0.0f, -0.35f, 3.2f),
                frameCount,
                (i) =>
                {
                    float offset = i * 0.055f;
                    rig.WaterMaterial.SetFloat("_AnimTimeOffset", offset);
                    rig.FloorMaterial.SetFloat("_AnimTimeOffset", offset);
                    return Path.Combine(outDir, $"wave_{i:D3}.png");
                });
        }

        private static ShowcaseSequenceReport CaptureWakeLoopFrames(
            WoterDynamicWaveField field, GameObject buoy, string outDir, int frameCount)
        {
            const int subSteps = 2;
            float dPhase = (Mathf.PI * 2.0f) / (frameCount * subSteps);
            float phase = -30.0f * dPhase;
            Vector3 prevPos = new Vector3(0.85f + 3.85f * Mathf.Cos(phase), 0.0f, 2.35f * Mathf.Sin(phase));

            for (int w = 0; w < 30; w++)
            {
                phase += dPhase;
                Vector3 nextPos = new Vector3(0.85f + 3.85f * Mathf.Cos(phase), 0.0f, 2.35f * Mathf.Sin(phase));
                prevPos = AdvanceBuoySubstep(field, buoy, prevPos, nextPos);
            }

            return RunCameraCaptureLoop(
                new Vector3(0.35f, 5.4f, -6.6f),
                new Vector3(0.85f, -0.35f, 0.1f),
                frameCount,
                (i) =>
                {
                    for (int s = 0; s < subSteps; s++)
                    {
                        phase += dPhase;
                        Vector3 nextPos = new Vector3(0.85f + 3.85f * Mathf.Cos(phase), 0.0f, 2.35f * Mathf.Sin(phase));
                        prevPos = AdvanceBuoySubstep(field, buoy, prevPos, nextPos);
                    }

                    return Path.Combine(outDir, $"wake_{i:D3}.png");
                });
        }

        private static Vector3 AdvanceBuoySubstep(
            WoterDynamicWaveField field, GameObject buoy, Vector3 prevPos, Vector3 nextPos)
        {
            buoy.transform.position = nextPos;
            Vector4 bounds = field.PackedBounds;
            field.QueueWakeSegment(new SweptWakeSegment
            {
                PrevUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(prevPos.x, prevPos.z), bounds),
                CurrUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(nextPos.x, nextPos.z), bounds),
                RadiusUv = 0.048f,
                Strength = 0.46f,
                BowBias = 1.35f
            });
            field.StepSimulation(WoterDynamicWaveField.FixedStepSeconds);
            return nextPos;
        }

        private static ShowcaseSequenceReport RunCameraCaptureLoop(
            Vector3 camPos, Vector3 lookTarget, int frameCount, Func<int, string> prepareAndGetPath)
        {
            GameObject camGo = new GameObject("__ShowcaseCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = camPos;
            cam.transform.LookAt(lookTarget, Vector3.up);
            cam.fieldOfView = 50.0f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 120.0f;
            cam.depthTextureMode = DepthTextureMode.Depth;

            RenderTexture rt = new RenderTexture(DefaultWidth, DefaultHeight, 24, RenderTextureFormat.ARGB32);
            Texture2D cpu = new Texture2D(DefaultWidth, DefaultHeight, TextureFormat.RGBA32, false);
            Color[] firstPx = null;
            Color[] lastPx = null;
            string firstPath = string.Empty;
            string lastPath = string.Empty;

            try
            {
                cam.targetTexture = rt;
                RenderTexture prev = RenderTexture.active;
                for (int i = 0; i < frameCount; i++)
                {
                    string path = prepareAndGetPath(i);
                    cam.Render();
                    RenderTexture.active = rt;
                    cpu.ReadPixels(new Rect(0, 0, DefaultWidth, DefaultHeight), 0, 0);
                    cpu.Apply();
                    File.WriteAllBytes(path, cpu.EncodeToPNG());
                    if (i == 0) { firstPath = path; firstPx = cpu.GetPixels(); }
                    if (i == frameCount - 1) { lastPath = path; lastPx = cpu.GetPixels(); }
                }

                RenderTexture.active = prev;
            }
            finally
            {
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(cpu);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            float delta = firstPx != null && lastPx != null ? WoterDynamicFrameCapturer.ComputeMeanRgbDelta(firstPx, lastPx) : 0.0f;
            return new ShowcaseSequenceReport { FirstFramePath = firstPath, LastFramePath = lastPath, FrameCount = frameCount, MeanMotionDelta = delta };
        }
    }
}
