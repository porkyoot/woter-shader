using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    [Serializable]
    public sealed class FarReflectionAlignmentReport
    {
        public string ContactSheetPath;
        public float OffAxisOpenWaterGhostOrangeRatio;
        public float FarOriginOpenWaterGhostOrangeRatio;
        public float FullMirrorOffAxisWallReflectionDelta;
        public float FullMirrorFarOriginDelta;
    }

    /// <summary>
    /// Verifies reflection alignment off-axis and far from (0,0,0) across Probes and FullMirror modes:
    ///   Top-Left     : Off-axis outside pavilion (-10.5, 1.45, 3.8) in Probes mode (0 ghost arch in open water)
    ///   Top-Right    : Far from origin (-34, 2.2, -26) in Probes mode (0 backwards dist<0 ghost projection)
    ///   Bottom-Left  : Off-axis outside pavilion (-10.5, 1.45, 3.8) in FullMirror mode (1:1 aligned reflection)
    ///   Bottom-Right : Far from origin (-24, 2.2, -12) looking at pavilion in FullMirror mode (1:1 aligned)
    /// </summary>
    public static class WoterFarReflectionTestHarness
    {
        public static FarReflectionAlignmentReport RunFarAlignmentSuite(string outputDir, int res = 320)
        {
            return WoterPlanarMirrorSimulator.RunInOpticalTank(
                outputDir,
                "far_reflection_report.json",
                (rig, tiles) => ExecuteSuite(rig, outputDir, res, tiles));
        }

        private struct SuiteContext
        {
            public WoterTestSceneRig Rig;
            public ReflectionProbe Probe;
            public Camera Cam;
            public RenderTexture Rt;
        }

        private static FarReflectionAlignmentReport ExecuteSuite(
            WoterTestSceneRig rig, string outDir, int res, List<Texture2D> tiles)
        {
            BuildPavilionAndProbe(rig, out ReflectionProbe probe);
            RenderTexture rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            GameObject camGo = new GameObject("__FarReflCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 56.0f;

            try
            {
                SuiteContext ctx = new SuiteContext { Rig = rig, Probe = probe, Cam = cam, Rt = rt };
                return CaptureAllAnglesAndReport(ctx, outDir, tiles);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static FarReflectionAlignmentReport CaptureAllAnglesAndReport(
            SuiteContext ctx, string outDir, List<Texture2D> tiles)
        {
            ctx.Rig.WaterMaterial.SetTexture("_ReflectionTex0", null);
            WoterVrcMirrorConfigurator.SetReflectionMode(ctx.Rig.WaterMaterial, WoterReflectionMode.Probes);

            Aim(ctx.Cam, new Vector3(-10.5f, 1.45f, 3.8f), new Vector3(0.5f, 1.15f, 12.2f));
            Texture2D offAxisProbes = WoterPlanarMirrorSimulator.CaptureCameraFrame(ctx.Cam, ctx.Rt);
            tiles.Add(offAxisProbes);

            Aim(ctx.Cam, new Vector3(-34.0f, 2.2f, -26.0f), new Vector3(-24.0f, 0.2f, -6.0f));
            Texture2D farProbes = WoterPlanarMirrorSimulator.CaptureCameraFrame(ctx.Cam, ctx.Rt);
            tiles.Add(farProbes);

            ctx.Probe.enabled = false;
            WoterVrcMirrorConfigurator.SetReflectionMode(ctx.Rig.WaterMaterial, WoterReflectionMode.FullMirror);

            Aim(ctx.Cam, new Vector3(-10.5f, 1.45f, 3.8f), new Vector3(0.5f, 1.15f, 12.2f));
            Texture2D offAxisMirror = CaptureWithFullMirror(ctx.Rig, ctx.Cam, ctx.Rt);
            tiles.Add(offAxisMirror);

            Aim(ctx.Cam, new Vector3(-22.0f, 2.2f, -10.0f), new Vector3(0.0f, 1.4f, 11.5f));
            Texture2D farBaseline = CaptureNoMirrorBaseline(ctx.Rig, ctx.Cam, ctx.Rt);
            Texture2D farMirror = CaptureWithFullMirror(ctx.Rig, ctx.Cam, ctx.Rt);
            tiles.Add(farMirror);

            string sheetPath = Path.Combine(outDir, "11_far_reflection_alignment_2x2.png");
            LutDiagnosticSheetRenderer.Write2x2TileSheet(sheetPath, ctx.Rt.width, tiles);
            float farDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(farBaseline, farMirror);
            UnityEngine.Object.DestroyImmediate(farBaseline);

            return new FarReflectionAlignmentReport
            {
                ContactSheetPath = sheetPath,
                OffAxisOpenWaterGhostOrangeRatio = MeasureOpenWaterOrangeLeakRatio(offAxisProbes),
                FarOriginOpenWaterGhostOrangeRatio = MeasureOpenWaterOrangeLeakRatio(farProbes),
                FullMirrorOffAxisWallReflectionDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(offAxisProbes, offAxisMirror),
                FullMirrorFarOriginDelta = farDelta
            };
        }

        private static void BuildPavilionAndProbe(WoterTestSceneRig rig, out ReflectionProbe probe)
        {
            Transform waterTf = rig.Root.transform.Find("WaterSurface");
            waterTf.gameObject.layer = PlanarReflectionMath.WaterLayer;
            // Explicitly stress BlendProbes (single local probe, blendWeight == 1.0) so stale SpecCube1 beams are caught.
            waterTf.GetComponent<Renderer>().reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;

            Material stone = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.80f, 0.82f, 0.84f, 1.0f));
            Material orange = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.94f, 0.42f, 0.16f, 1.0f));
            rig.TrackAsset(stone);
            rig.TrackAsset(orange);

            SpawnCube(rig.Root.transform, new Bounds(new Vector3(-5.2f, 2.0f, 10.5f), new Vector3(0.4f, 4.4f, 8.4f)), stone);
            SpawnCube(rig.Root.transform, new Bounds(new Vector3(5.2f, 2.0f, 10.5f), new Vector3(0.4f, 4.4f, 8.4f)), stone);
            SpawnCube(rig.Root.transform, new Bounds(new Vector3(0.0f, 2.0f, 14.5f), new Vector3(10.8f, 4.4f, 0.4f)), stone);
            SpawnCube(rig.Root.transform, new Bounds(new Vector3(0.0f, 4.25f, 10.5f), new Vector3(10.8f, 0.35f, 8.4f)), stone);
            SpawnCube(rig.Root.transform, new Bounds(new Vector3(-4.2f, 1.8f, 13.5f), new Vector3(1.2f, 4.6f, 1.2f)), orange);
            SpawnCube(rig.Root.transform, new Bounds(new Vector3(4.2f, 1.8f, 13.5f), new Vector3(1.2f, 4.6f, 1.2f)), orange);
            SpawnCube(rig.Root.transform, new Bounds(new Vector3(0.0f, 4.0f, 13.5f), new Vector3(10.0f, 0.8f, 1.3f)), orange);

            GameObject probeGo = new GameObject("__PavilionTestProbe__");
            probeGo.transform.SetParent(rig.Root.transform, false);
            probeGo.transform.position = new Vector3(0.0f, 0.35f, 10.4f);
            probe = probeGo.AddComponent<ReflectionProbe>();
            probe.boxProjection = true;
            probe.center = new Vector3(0.0f, 1.85f, 0.0f);
            probe.size = new Vector3(10.6f, 4.8f, 8.6f);
            probe.cullingMask = PlanarReflectionMath.ComputeFullMirrorLayerMask();

            Cubemap baked = WoterPlanarMirrorSimulator.BakeSynchronousProbeCubemap(probe, 128);
            rig.TrackAsset(baked);
        }

        private static Texture2D CaptureWithFullMirror(WoterTestSceneRig rig, Camera cam, RenderTexture viewRt)
        {
            RenderTexture mirrorRt = WoterPlanarMirrorSimulator.RenderPlanarMirrorTexture(
                cam, 0.0f, PlanarReflectionMath.ComputeFullMirrorLayerMask(), transparentAvatarClear: false);
            try
            {
                rig.WaterMaterial.SetTexture("_ReflectionTex0", mirrorRt);
                return WoterPlanarMirrorSimulator.CaptureCameraFrame(cam, viewRt);
            }
            finally
            {
                rig.WaterMaterial.SetTexture("_ReflectionTex0", null);
                mirrorRt.Release();
                UnityEngine.Object.DestroyImmediate(mirrorRt);
            }
        }

        private static Texture2D CaptureNoMirrorBaseline(WoterTestSceneRig rig, Camera cam, RenderTexture viewRt)
        {
            rig.WaterMaterial.SetTexture("_ReflectionTex0", null);
            return WoterPlanarMirrorSimulator.CaptureCameraFrame(cam, viewRt);
        }

        // Measures warm orange pixels (R - B > 0.16) on the left-side open water (x in 5%..45%, y in 15%..48%).
        private static float MeasureOpenWaterOrangeLeakRatio(Texture2D tex)
        {
            Color[] px = tex.GetPixels();
            int w = tex.width;
            int h = tex.height;
            int orangeHits = 0;
            int total = 0;
            for (int y = (int)(h * 0.15f); y < (int)(h * 0.48f); y++)
            {
                for (int x = (int)(w * 0.05f); x < (int)(w * 0.45f); x++)
                {
                    Color c = px[y * w + x];
                    if (c.r - c.b > 0.16f && c.r > 0.32f) orangeHits++;
                    total++;
                }
            }

            return total > 0 ? (float)orangeHits / total : 0.0f;
        }

        private static void Aim(Camera cam, Vector3 pos, Vector3 target)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(target, Vector3.up);
        }

        private static void SpawnCube(Transform parent, Bounds b, Material mat)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.transform.SetParent(parent, false);
            c.transform.position = b.center;
            c.transform.localScale = b.size;
            c.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
