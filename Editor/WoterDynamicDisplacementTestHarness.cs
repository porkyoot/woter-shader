using System.IO;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    public struct DynamicDisplacementTestReport
    {
        public float WakeVsCalmSurfaceDelta;
        public float EdgeBouncePeakHeight;
        public float ProjectorWakeDelta;
        public float SleptResidualFade;
        public int SleepExtraBlits;
        public string ContactSheetPath;
    }

    /// <summary>
    /// Calibrated 2x2 GPU visual verification harness for Dynamic Water Displacement:
    ///   Top-Left     : Fast swept buoy bow-wave + connected V-wake on Surface & Caustic Floor (no rings)
    ///   Top-Right    : Wave packet bouncing cleanly off the bounded mesh edge (Neumann EdgeBounce=1)
    ///   Bottom-Left  : Indoor pool walls & ceiling projector reacting to the same unified dynamic LUT
    ///   Bottom-Right : Artificial fade-out & 0.00 ms auto-sleep return to calm water
    /// </summary>
    public static class WoterDynamicDisplacementTestHarness
    {
        private const int TileSize = 320;

        private struct IndoorWakeCapture
        {
            public float Delta;
            public Color[] Pixels;
        }

        public static DynamicDisplacementTestReport RenderVerificationSheet(
            Texture2D lutTexture,
            LutBakeSettings settings,
            string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            string sheetPath = Path.Combine(outputDir, "10_dynamic_displacement_2x2.png");

            using (WoterTestSceneRig rig = WoterTestSceneBuilder.BuildOpticalTestTank(lutTexture, settings))
            {
                WoterDynamicWaveField field = SetupFieldAndBuoy(rig, out GameObject buoy);
                Color[] calmPixels = WoterDynamicFrameCapturer.CaptureFrame(
                    new Vector3(0.0f, 5.2f, -6.2f), new Vector3(0.0f, -0.3f, 0.2f), TileSize);

                SweepBuoy(field, buoy, new Vector3(-4.0f, 0.0f, -1.8f), new Vector3(2.2f, 0.0f, 1.4f));
                Color[] wakePixels = WoterDynamicFrameCapturer.CaptureFrame(
                    new Vector3(0.0f, 5.2f, -6.2f), new Vector3(0.0f, -0.3f, 0.2f), TileSize);

                float bouncePeak = RunEdgeBounceTile(rig, field, buoy, out Color[] bouncePixels);
                IndoorWakeCapture projCap = CaptureIndoorProjectorWake(rig, field, buoy, lutTexture);
                Color[] sleptPixels = RunSleepCycleAndCapture(field, buoy, out int extraBlits);

                WoterDynamicFrameCapturer.WriteContactSheet2x2(
                    new[] { wakePixels, bouncePixels, projCap.Pixels, sleptPixels }, TileSize, sheetPath);
                return new DynamicDisplacementTestReport
                {
                    WakeVsCalmSurfaceDelta = WoterDynamicFrameCapturer.ComputeMeanRgbDelta(calmPixels, wakePixels),
                    EdgeBouncePeakHeight = bouncePeak,
                    ProjectorWakeDelta = projCap.Delta,
                    SleptResidualFade = field.CurrentFade,
                    SleepExtraBlits = extraBlits,
                    ContactSheetPath = sheetPath
                };
            }
        }

        private static WoterDynamicWaveField SetupFieldAndBuoy(WoterTestSceneRig rig, out GameObject buoy)
        {
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                rig.WaterMaterial, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                rig.FloorMaterial, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            rig.WaterMaterial.SetFloat("_DynamicWaveStrength", 1.85f);
            rig.WaterMaterial.SetFloat("_DynamicVertexHeight", 0.16f);
            rig.WaterMaterial.SetFloat("_RippleStrength", 0.42f);
            rig.FloorMaterial.SetFloat("_DynamicWaveStrength", 1.85f);
            rig.FloorMaterial.SetFloat("_RippleStrength", 0.55f);

            GameObject fieldGo = new GameObject("__TestWaveField__");
            fieldGo.transform.SetParent(rig.Root.transform, false);
            WoterDynamicWaveField field = fieldGo.AddComponent<WoterDynamicWaveField>();
            field.Resolution = 96;
            field.DomainSizeXz = new Vector2(12.0f, 12.0f);
            field.WaveParams = DynamicWaveParams.Default;

            buoy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            buoy.name = "TestWakeBuoy";
            buoy.transform.SetParent(rig.Root.transform, false);
            buoy.transform.localScale = new Vector3(0.85f, 0.55f, 0.85f);
            Material mat = new Material(Shader.Find("Standard")) { color = new Color(0.98f, 0.42f, 0.14f, 1.0f) };
            rig.TrackAsset(mat);
            buoy.GetComponent<Renderer>().sharedMaterial = mat;
            return field;
        }

        private static float RunEdgeBounceTile(
            WoterTestSceneRig rig, WoterDynamicWaveField field, GameObject buoy, out Color[] bouncePixels)
        {
            // Place a visible stone pool coping edge right along the +X domain boundary (x = +6.0m).
            GameObject edgeWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edgeWall.transform.SetParent(rig.Root.transform, false);
            edgeWall.transform.position = new Vector3(6.2f, -0.3f, 0.0f);
            edgeWall.transform.localScale = new Vector3(0.4f, 1.4f, 12.4f);

            field.ClearSimulation();
            SweepBuoy(field, buoy, new Vector3(2.0f, 0.0f, 0.0f), new Vector3(4.9f, 0.0f, 0.0f));
            float peak = StepAndMeasureBounce(field, 44);
            bouncePixels = WoterDynamicFrameCapturer.CaptureFrame(
                new Vector3(2.4f, 5.6f, -5.8f), new Vector3(3.6f, -0.2f, 0.0f), TileSize);
            Object.DestroyImmediate(edgeWall);
            return peak;
        }

        private static void SweepBuoy(WoterDynamicWaveField field, GameObject buoy, Vector3 fromPos, Vector3 toPos)
        {
            const int steps = 22;
            Vector4 bounds = field.PackedBounds;
            Vector3 prev = fromPos;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 curr = Vector3.Lerp(fromPos, toPos, (float)i / steps);
                buoy.transform.position = curr;
                field.QueueWakeSegment(new SweptWakeSegment
                {
                    PrevUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(prev.x, prev.z), bounds),
                    CurrUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(curr.x, curr.z), bounds),
                    RadiusUv = 0.048f,
                    Strength = 0.45f,
                    BowBias = 1.35f
                });
                field.StepSimulation(WoterDynamicWaveField.FixedStepSeconds);
                prev = curr;
            }
        }

        private static float StepAndMeasureBounce(WoterDynamicWaveField field, int idleSteps)
        {
            for (int i = 0; i < idleSteps; i++) field.StepSimulation(WoterDynamicWaveField.FixedStepSeconds);
            RenderTexture lut = field.DynamicLutTexture;
            if (lut == null) return 0.0f;

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = lut;
            Texture2D cpu = new Texture2D(lut.width, lut.height, TextureFormat.RGBAHalf, false, true);
            cpu.ReadPixels(new Rect(0, 0, lut.width, lut.height), 0, 0);
            cpu.Apply();
            RenderTexture.active = prev;

            Color[] px = cpu.GetPixels();
            Object.DestroyImmediate(cpu);

            float maxAbsHeight = 0.0f;
            for (int y = 40; y < 88; y++)
            {
                for (int x = 64; x < 120; x++)
                {
                    float h = Mathf.Abs(px[y * lut.width + x].b);
                    if (h > maxAbsHeight) maxAbsHeight = h;
                }
            }

            return maxAbsHeight;
        }

        private static IndoorWakeCapture CaptureIndoorProjectorWake(
            WoterTestSceneRig rig, WoterDynamicWaveField field, GameObject buoy, Texture2D lutTexture)
        {
            Material wallMat = new Material(Shader.Find("Standard")) { color = new Color(0.78f, 0.80f, 0.82f, 1.0f) };
            Material projMat = new Material(Shader.Find(WoterCompanionMaterialLocator.ProjectorShaderName));
            WoterProjectorPrefabBuilder.ApplyDefaultProjectorProperties(projMat, lutTexture);
            projMat.SetFloat("_WaterSurfaceY", 0.0f);
            projMat.SetFloat("_CausticIntensity", 1.15f);
            projMat.SetFloat("_DynamicWaveStrength", 2.20f);
            projMat.SetFloat("_RippleStrength", 0.55f);
            rig.TrackAsset(wallMat);
            rig.TrackAsset(projMat);

            GameObject room = new GameObject("TestDynamicRoom");
            room.transform.SetParent(rig.Root.transform, false);
            Vector3[] centers = { new Vector3(-4.6f, 2.1f, 1.5f), new Vector3(4.6f, 2.1f, 1.5f), new Vector3(0.0f, 2.1f, 5.4f), new Vector3(0.0f, 4.2f, 1.5f), new Vector3(0.0f, 2.2f, 1.5f) };
            Vector3[] sizes = { new Vector3(0.4f, 4.4f, 8.2f), new Vector3(0.4f, 4.4f, 8.2f), new Vector3(9.6f, 4.4f, 0.4f), new Vector3(9.6f, 0.35f, 8.2f), new Vector3(11.0f, 4.8f, 11.0f) };
            for (int i = 0; i < centers.Length; i++)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(room.transform, false);
                c.transform.position = centers[i];
                c.transform.localScale = sizes[i];
                c.GetComponent<Renderer>().sharedMaterial = i < 4 ? wallMat : projMat;
            }

            field.ClearSimulation();
            Color[] calmRoom = WoterDynamicFrameCapturer.CaptureFrame(
                new Vector3(0.0f, 1.65f, -3.8f), new Vector3(0.0f, 1.55f, 4.5f), TileSize);
            SweepBuoy(field, buoy, new Vector3(-2.6f, 0.0f, 0.4f), new Vector3(2.4f, 0.0f, 2.2f));
            Color[] wakePixels = WoterDynamicFrameCapturer.CaptureFrame(
                new Vector3(0.0f, 1.65f, -3.8f), new Vector3(0.0f, 1.55f, 4.5f), TileSize);
            Object.DestroyImmediate(room);
            return new IndoorWakeCapture
            {
                Delta = WoterDynamicFrameCapturer.ComputeMeanRgbDelta(calmRoom, wakePixels),
                Pixels = wakePixels
            };
        }

        private static Color[] RunSleepCycleAndCapture(WoterDynamicWaveField field, GameObject buoy, out int extraBlits)
        {
            DynamicWaveParams fastSleep = DynamicWaveParams.Default;
            fastSleep.AutoSleepSeconds = 2.0f;
            fastSleep.ArtificialFadeSeconds = 0.8f;
            field.WaveParams = fastSleep;
            for (int s = 0; s < 55; s++) field.StepSimulation(0.045f);

            int blitsAtSleep = field.TotalBlitDispatches;
            for (int s = 0; s < 15; s++) field.StepSimulation(0.045f);
            extraBlits = field.TotalBlitDispatches - blitsAtSleep;
            buoy.transform.position = new Vector3(0.0f, -3.5f, 0.0f);
            return WoterDynamicFrameCapturer.CaptureFrame(
                new Vector3(0.0f, 5.2f, -6.2f), new Vector3(0.0f, -0.3f, 0.2f), TileSize);
        }
    }
}
