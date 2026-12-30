using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    [Serializable]
    public sealed class ProjectorSuiteReport
    {
        public string ContactSheetPath;
        public float DepthVolumeVsBaselineDelta;
        public float AnimatedEvolutionDelta;
        public float SunAngleShiftDelta;
        public float SurfaceOverlayQuestDelta;
    }

    /// <summary>
    /// Verifies indoor pool wall & ceiling reflected water patterns across DepthVolume (1 draw call),
    /// animated LUT evolution, directional sun-angle shift, and zero-depth Quest SurfaceOverlay fallback.
    /// </summary>
    public static class WoterPatternProjectorTestHarness
    {
        private sealed class PoolRoomSession
        {
            public WoterTestSceneRig Rig;
            public Camera Camera;
            public RenderTexture ViewRt;
            public GameObject ProjectorCube;
            public GameObject OverlayWallQuad;
            public Material ProjectorMat;
        }

        [MenuItem("Tools/WoterShoder/Run Indoor Pool Pattern Projector Render Suite")]
        public static void RunFromCli()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string outDir = Path.Combine(Path.GetTempPath(), "woter-projector-suite");
            RunProjectorSuite(outDir, 640);
        }

        public static ProjectorSuiteReport RunProjectorSuite(string outputDir, int viewRes = 256)
        {
            return WoterPlanarMirrorSimulator.RunInOpticalTank(
                outputDir,
                "projector_report.json",
                (rig, tiles) => ExecuteInPoolRoom(rig, outputDir, viewRes, tiles));
        }

        private static ProjectorSuiteReport ExecuteInPoolRoom(
            WoterTestSceneRig rig,
            string outDir,
            int res,
            List<Texture2D> tiles)
        {
            GameObject camGo = CreateIndoorPoolCamera();
            Camera cam = camGo.GetComponent<Camera>();
            RenderTexture rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 1
            };

            PoolRoomSession session = BuildPoolRoomSession(rig, cam, rt);
            try
            {
                return CaptureRoomTilesAndMetrics(session, outDir, tiles);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static PoolRoomSession BuildPoolRoomSession(
            WoterTestSceneRig rig,
            Camera cam,
            RenderTexture rt)
        {
            Texture2D lut = rig.WaterMaterial.GetTexture("_DistortionLUT") as Texture2D;
            SpawnPoolRoomArchitecture(rig);

            Shader projShader = Shader.Find(WoterCompanionMaterialLocator.ProjectorShaderName);
            Material projMat = new Material(projShader) { name = "TestProjectorMat" };
            WoterProjectorPrefabBuilder.ApplyDefaultProjectorProperties(projMat, lut);
            projMat.SetFloat("_WaterSurfaceY", 0.0f);
            rig.TrackAsset(projMat);

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "TestPatternProjectorCube";
            cube.transform.SetParent(rig.Root.transform, false);
            cube.transform.position = new Vector3(0.0f, 2.2f, 5.2f);
            cube.transform.localScale = new Vector3(9.4f, 4.8f, 10.2f);
            cube.GetComponent<Renderer>().sharedMaterial = projMat;

            GameObject overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            overlay.name = "QuestOverlayBackWall";
            overlay.transform.SetParent(rig.Root.transform, false);
            overlay.transform.position = new Vector3(0.0f, 2.1f, 9.36f);
            overlay.transform.localScale = new Vector3(8.0f, 3.9f, 1.0f);
            overlay.GetComponent<Renderer>().sharedMaterial = projMat;
            overlay.SetActive(false);

            return new PoolRoomSession
            {
                Rig = rig,
                Camera = cam,
                ViewRt = rt,
                ProjectorCube = cube,
                OverlayWallQuad = overlay,
                ProjectorMat = projMat
            };
        }

        private static void SpawnPoolRoomArchitecture(WoterTestSceneRig rig)
        {
            Material wallMat = WoterPlanarMirrorSimulator.CreateStandardTestMaterial(new Color(0.76f, 0.78f, 0.80f, 1.0f));
            rig.TrackAsset(wallMat);

            rig.SunLight.transform.rotation = Quaternion.Euler(46.0f, 24.0f, 0.0f);
            GameObject fillGo = new GameObject("PoolRoomFillLight");
            fillGo.transform.SetParent(rig.Root.transform, false);
            fillGo.transform.position = new Vector3(0.0f, 2.4f, 4.2f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 16.0f;
            fill.intensity = 1.35f;
            fill.color = new Color(0.84f, 0.90f, 0.96f, 1.0f);

            SpawnRoomWall(rig.Root.transform, "RoomWall_Left", new Bounds(new Vector3(-4.2f, 2.0f, 5.0f), new Vector3(0.4f, 4.4f, 11.0f)), wallMat);
            SpawnRoomWall(rig.Root.transform, "RoomWall_Right", new Bounds(new Vector3(4.2f, 2.0f, 5.0f), new Vector3(0.4f, 4.4f, 11.0f)), wallMat);
            SpawnRoomWall(rig.Root.transform, "RoomWall_Back", new Bounds(new Vector3(0.0f, 2.0f, 9.6f), new Vector3(8.8f, 4.4f, 0.4f)), wallMat);
            SpawnRoomWall(rig.Root.transform, "RoomCeiling", new Bounds(new Vector3(0.0f, 4.15f, 5.2f), new Vector3(8.8f, 0.35f, 9.6f)), wallMat);
            SpawnRoomWall(rig.Root.transform, "PoolColumn", new Bounds(new Vector3(-1.9f, 1.9f, 6.4f), new Vector3(0.8f, 4.2f, 0.8f)), wallMat);
        }

        private static ProjectorSuiteReport CaptureRoomTilesAndMetrics(
            PoolRoomSession s,
            string outDir,
            List<Texture2D> tiles)
        {
            s.Camera.depthTextureMode = DepthTextureMode.Depth;
            s.ProjectorCube.SetActive(false);
            Texture2D baseline = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(baseline);

            s.ProjectorCube.SetActive(true);
            WoterProjectorPrefabBuilder.SetProjectorMode(s.ProjectorMat, WoterProjectorMode.DepthVolume);
            s.ProjectorMat.SetFloat("_AnimTimeOffset", 0.0f);
            Texture2D depthT0 = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(depthT0);

            s.ProjectorMat.SetFloat("_AnimTimeOffset", 1.15f);
            Texture2D depthT1 = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(depthT1);

            s.ProjectorMat.SetFloat("_AnimTimeOffset", 0.0f);
            s.Rig.SunLight.transform.rotation = Quaternion.Euler(34.0f, 84.0f, 0.0f);
            Texture2D sunRotated = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            float sunShiftDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(depthT0, sunRotated);
            UnityEngine.Object.DestroyImmediate(sunRotated);

            s.Rig.SunLight.transform.rotation = Quaternion.Euler(45.0f, 194.0f, 0.0f);
            s.ProjectorCube.SetActive(false);
            s.OverlayWallQuad.SetActive(true);
            s.Camera.depthTextureMode = DepthTextureMode.None;
            WoterProjectorPrefabBuilder.SetProjectorMode(s.ProjectorMat, WoterProjectorMode.SurfaceOverlay);
            Texture2D questOverlay = WoterPlanarMirrorSimulator.CaptureCameraFrame(s.Camera, s.ViewRt);
            tiles.Add(questOverlay);

            string sheetPath = Path.Combine(outDir, "09_indoor_pool_projector_2x2.png");
            LutDiagnosticSheetRenderer.Write2x2TileSheet(sheetPath, s.ViewRt.width, tiles);

            return new ProjectorSuiteReport
            {
                ContactSheetPath = sheetPath,
                DepthVolumeVsBaselineDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(baseline, depthT0),
                AnimatedEvolutionDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(depthT0, depthT1),
                SunAngleShiftDelta = sunShiftDelta,
                SurfaceOverlayQuestDelta = WoterPlanarMirrorSimulator.ComputeMeanRgbDelta(baseline, questOverlay)
            };
        }

        private static GameObject CreateIndoorPoolCamera()
        {
            GameObject camGo = new GameObject("__WoterPoolRoomCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 62.0f;
            cam.depthTextureMode = DepthTextureMode.Depth;
            cam.transform.position = new Vector3(0.4f, 1.55f, 0.8f);
            cam.transform.LookAt(new Vector3(-0.2f, 2.05f, 9.2f), Vector3.up);
            return camGo;
        }

        private static void SpawnRoomWall(Transform parent, string name, Bounds box, Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = box.center;
            cube.transform.localScale = box.size;
            cube.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
