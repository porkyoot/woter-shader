using System;
using System.Collections.Generic;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Disposable calibrated pool tank rig (water surface, caustic-receiving floor, submerged depth markers,
    /// above-water reference pillars, sun directional light, and procedural skybox) for physical shader tests.
    /// </summary>
    public sealed class WoterTestSceneRig : IDisposable
    {
        public GameObject Root { get; }
        public Material SkyboxMaterial { get; }
        public Material WaterMaterial { get; }
        public Material FloorMaterial { get; }
        public Light SunLight { get; }
        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();
        private readonly List<Light> _temporarilyMutedLights = new List<Light>();
        private readonly Material _previousSkybox;
        private readonly Light _previousSun;

        public WoterTestSceneRig(
            GameObject root,
            Material skybox,
            Material waterMat,
            Material floorMat)
        {
            Root = root;
            SkyboxMaterial = skybox;
            WaterMaterial = waterMat;
            FloorMaterial = floorMat;
            SunLight = root.GetComponentInChildren<Light>();
            _previousSkybox = RenderSettings.skybox;
            _previousSun = RenderSettings.sun;
            RenderSettings.skybox = skybox;
            RenderSettings.sun = SunLight;

            foreach (Light sceneLight in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (sceneLight != null && sceneLight.enabled && !sceneLight.transform.IsChildOf(root.transform))
                {
                    sceneLight.enabled = false;
                    _temporarilyMutedLights.Add(sceneLight);
                }
            }
        }

        public void TrackAsset(UnityEngine.Object asset)
        {
            if (asset != null) _ownedAssets.Add(asset);
        }

        public void Dispose()
        {
            RenderSettings.skybox = _previousSkybox;
            RenderSettings.sun = _previousSun;
            foreach (Light muted in _temporarilyMutedLights)
            {
                if (muted != null) muted.enabled = true;
            }

            _temporarilyMutedLights.Clear();
            if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            foreach (UnityEngine.Object obj in _ownedAssets)
            {
                if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }

            _ownedAssets.Clear();
        }
    }

    /// <summary>
    /// Constructs a deterministic water optical test tank in the active Unity scene.
    /// </summary>
    public static class WoterTestSceneBuilder
    {
        public static WoterTestSceneRig BuildOpticalTestTank(Texture2D lutTexture, LutBakeSettings settings)
        {
            if (lutTexture == null) throw new ArgumentNullException(nameof(lutTexture));

            Shader waterShader = RequireShader(WoterCompanionMaterialLocator.SurfaceShaderName);
            Shader floorShader = RequireShader(WoterCompanionMaterialLocator.CausticFloorShaderName);
            Shader skyShader = RequireShader("Skybox/Procedural");

            Material skyMat = CreateProceduralSky(skyShader);
            Material waterMat = CreateWaterMaterial(waterShader, lutTexture);
            Material floorMat = CreateFloorMaterial(floorShader, lutTexture, settings);
            WoterMaterialSyncService.SyncSharedSettings(waterMat, floorMat);

            GameObject root = new GameObject("__WoterOpticalTestTank__");
            CreateSunLight(root.transform);
            CreatePoolFloorAndWalls(root.transform, floorMat);
            CreateReferenceMarkers(root.transform, floorMat);
            CreateWaterSurface(root.transform, waterMat);

            WoterTestSceneRig rig = new WoterTestSceneRig(root, skyMat, waterMat, floorMat);
            rig.TrackAsset(skyMat);
            rig.TrackAsset(waterMat);
            rig.TrackAsset(floorMat);
            return rig;
        }

        private static Shader RequireShader(string name)
        {
            Shader s = Shader.Find(name);
            if (s == null)
            {
                throw new InvalidOperationException($"Required shader '{name}' was not found by Unity.");
            }

            return s;
        }

        private static Material CreateProceduralSky(Shader skyShader)
        {
            Material sky = new Material(skyShader) { name = "WoterTestSky" };
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6.0f);
            sky.SetFloat("_AtmosphereThickness", 0.88f);
            sky.SetColor("_SkyTint", new Color(0.50f, 0.52f, 0.56f, 1.0f));
            sky.SetColor("_GroundColor", new Color(0.20f, 0.28f, 0.36f, 1.0f));
            sky.SetFloat("_Exposure", 1.15f);
            return sky;
        }

        private static Material CreateWaterMaterial(Shader shader, Texture2D lut)
        {
            Material mat = new Material(shader) { name = "WoterTestSurfaceMat" };
            WoterPrefabBuilder.ApplyDefaultWaterProperties(mat, lut);
            return mat;
        }

        private static Material CreateFloorMaterial(Shader shader, Texture2D lut, LutBakeSettings cfg)
        {
            Material mat = new Material(shader) { name = "WoterTestCausticFloorMat" };
            mat.SetTexture("_DistortionLUT", lut);
            mat.SetFloat("_LutMaxCaustic", cfg.MaxCausticIrradiance);
            mat.SetFloat("_WaveTiling", 0.24f);
            mat.SetFloat("_WaterSurfaceY", 0.0f);
            mat.SetFloat("_CausticIntensity", 0.92f);
            mat.SetFloat("_ChromaticDispersion", 0.0018f);
            return mat;
        }

        private static void CreateSunLight(Transform parent)
        {
            GameObject sunGo = new GameObject("SunLight");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(45.0f, 194.0f, 0.0f);
            Light light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.97f, 0.90f, 1.0f);
            light.intensity = 1.20f;
            light.shadows = LightShadows.None;
        }

        private static void CreatePoolFloorAndWalls(Transform parent, Material floorMat)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "PoolFloor";
            floor.transform.SetParent(parent, false);
            floor.transform.position = new Vector3(0.0f, -2.2f, 0.0f);
            floor.transform.localScale = new Vector3(45.0f, 1.0f, 45.0f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
        }

        private static void CreateReferenceMarkers(Transform parent, Material floorMat)
        {
            Vector3[] spherePositions =
            {
                new Vector3(-1.4f, -1.55f, 1.8f),
                new Vector3(1.5f, -0.85f, 2.6f),
                new Vector3(0.0f, 0.45f, 4.2f)
            };

            for (int i = 0; i < spherePositions.Length; i++)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"DepthSphere_{i}";
                sphere.transform.SetParent(parent, false);
                sphere.transform.position = spherePositions[i];
                sphere.transform.localScale = Vector3.one * 0.95f;
                sphere.GetComponent<Renderer>().sharedMaterial = floorMat;
            }

            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "HalfSubmergedPillar";
            pillar.transform.SetParent(parent, false);
            pillar.transform.position = new Vector3(-2.4f, -0.6f, 5.0f);
            pillar.transform.localScale = new Vector3(0.8f, 1.8f, 0.8f);
            pillar.GetComponent<Renderer>().sharedMaterial = floorMat;
        }

        private static void CreateWaterSurface(Transform parent, Material waterMat)
        {
            GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "WaterSurface";
            water.transform.SetParent(parent, false);
            water.transform.position = Vector3.zero;
            water.transform.localScale = new Vector3(45.0f, 1.0f, 45.0f);
            water.GetComponent<Renderer>().sharedMaterial = waterMat;
        }
    }
}
