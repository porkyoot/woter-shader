using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Populates the active Unity/VRChat scene with calibrated natural daylight sun settings,
    /// a walkable shoreline deck, walk-in underwater ramp, caustic seabed, Box-Projected Reflection Probe,
    /// shoreline reflection arches, transparent glass panels, and VRChat-mirror-ready WoterBodyPlane.
    /// </summary>
    public static class WoterDemoScenePopulator
    {
        public const string ShowcaseRootName = "WoterLiveShowcase";
        public const string ShowcaseMatFolder = "Assets/Scenes/WoterShowcaseMaterials";
        public const float WaterLevelY = -0.15f;
        public const float SeabedLevelY = -2.40f;

        [InitializeOnLoadMethod]
        private static void ScheduleExistingShowcaseUpgrade()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
                Material pkgWater = AssetDatabase.LoadAssetAtPath<Material>(
                    pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
                WoterEnvironmentColorBaker.AutoRefreshIfEnvironmentChanged(pkgWater);

                GameObject existing = GameObject.Find(ShowcaseRootName);
                if (existing == null) return;
                Transform probeTf = existing.transform.Find(WoterVrcMirrorConfigurator.ProbeChildName);
                ReflectionProbe probe = probeTf != null ? probeTf.GetComponent<ReflectionProbe>() : null;
                Transform fieldTf = existing.transform.Find(WoterDynamicWaveDemoBuilder.WaveFieldObjectName);
                WoterDynamicWaveField field = fieldTf != null ? fieldTf.GetComponent<WoterDynamicWaveField>() : null;
                Transform projTf = existing.transform.Find("IndoorPoolPavilion/IndoorPoolPatternProjector");
                Transform panelTf = existing.transform.Find("WoterWallControlPanel");
                bool needsUpgrade = field == null
                    || field.Resolution != 96
                    || field.GetComponent<WoterAvatarWakeTracker>() == null
                    || field.GetComponent<WoterRealtimeSunShadowMap>() == null
                    || panelTf == null
                    || (projTf != null && projTf.localScale.x > 10.6f)
                    || (probe != null && probe.size.x > 12.0f);
                if (!needsUpgrade) return;
                PopulateActiveScene(saveScene: true);
                AssetDatabase.SaveAssets();
            };
        }

        [MenuItem("Tools/WoterShoder/Populate Walkable Water Showcase in Active Scene")]
        public static void PopulateActiveSceneMenu()
        {
            PopulateActiveScene(saveScene: true);
        }

        public static void PopulateDefaultWorldSceneFromCli()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            const string vrcScenePath = "Assets/Scenes/VRCDefaultWorldScene.unity";
            if (File.Exists(vrcScenePath))
            {
                EditorSceneManager.OpenScene(vrcScenePath, OpenSceneMode.Single);
            }

            PopulateActiveScene(saveScene: true);
            AssetDatabase.SaveAssets();
        }

        public static GameObject PopulateActiveScene(bool saveScene)
        {
            GameObject waterPrefab = WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.FloorMaterialFileName);

            GameObject existing = GameObject.Find(ShowcaseRootName);
            if (existing != null) Object.DestroyImmediate(existing);
            GameObject strayProbe = GameObject.Find(WoterVrcMirrorConfigurator.ProbeChildName);
            if (strayProbe != null) Object.DestroyImmediate(strayProbe);

            GameObject root = new GameObject(ShowcaseRootName);
            GameObject floor = GameObject.Find("Floor");
            if (floor != null)
            {
                floor.transform.position = new Vector3(0.0f, SeabedLevelY, 0.0f);
                Renderer r = floor.GetComponent<Renderer>();
                if (r != null && floorMat != null) r.sharedMaterial = floorMat;
            }

            CalibratePrimarySunLight(root.transform, saveScene);
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(0.0f, 1.65f, -2.4f);
                mainCam.transform.rotation = Quaternion.Euler(14.0f, 0.0f, 0.0f);
                mainCam.depthTextureMode |= DepthTextureMode.Depth;
            }

            SpawnLinkedWaterPlane(root.transform, waterPrefab, waterMat);
            BuildShorelineAndUnderwaterRamp(root.transform, floorMat);
            BuildSubmergedAndReflectionProps(root.transform, floorMat, saveScene);
            Material pavilionStone = WoterProjectorPrefabBuilder.GetOrCreateShowcaseMaterial(
                ShowcaseMatFolder, "WoterPavilionStone.mat", new Color(0.76f, 0.78f, 0.80f, 1.0f), saveScene);
            GameObject pavilion = WoterProjectorPrefabBuilder.SpawnIndoorPoolPavilion(root.transform, pkgRoot, pavilionStone);
            WoterDynamicWaveDemoBuilder.SpawnShowcaseWaveSystem(root.transform, WaterLevelY, saveScene);
            Transform projObjTf = pavilion.transform.Find("IndoorPoolPatternProjector");
            GameObject projObj = projObjTf != null ? projObjTf.gameObject : null;
            WoterWallPanelBuilder.SpawnMountedWallPanel(root.transform, pkgRoot, projObj);
            WoterEnvironmentColorBaker.AutoRefreshIfEnvironmentChanged(waterMat);

            Scene active = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(active);
            if (saveScene && !string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.SaveScene(active);
            }

            return root;
        }

        private static void CalibratePrimarySunLight(Transform fallbackParent, bool updateGlobalGi)
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].type == LightType.Directional)
                    {
                        sun = lights[i];
                        break;
                    }
                }
            }

            if (sun == null)
            {
                GameObject sunGo = new GameObject("Sun");
                sunGo.transform.SetParent(fallbackParent, false);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.color = new Color(1.00f, 0.96f, 0.88f, 1.0f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.35f;
            sun.renderMode = LightRenderMode.ForcePixel;
            sun.transform.rotation = Quaternion.Euler(38.0f, 152.0f, 0.0f);

            SerializedObject so = new SerializedObject(sun);
            SerializedProperty halo = so.FindProperty("m_DrawHalo");
            if (halo != null) halo.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            RenderSettings.sun = sun;
            if (updateGlobalGi)
            {
                RenderSettings.ambientIntensity = 1.0f;
                RenderSettings.reflectionIntensity = 1.0f;
                DynamicGI.UpdateEnvironment();
            }
        }

        private static void SpawnLinkedWaterPlane(Transform parent, GameObject waterPrefab, Material waterMat)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(waterPrefab, parent) as GameObject;
            if (instance == null) instance = Object.Instantiate(waterPrefab, parent);

            instance.name = "WoterBodyPlane";
            instance.layer = PlanarReflectionMath.WaterLayer;
            instance.transform.localPosition = new Vector3(0.0f, WaterLevelY, 0.0f);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = new Vector3(20.0f, 1.0f, 20.0f);

            WoterVrcMirrorConfigurator.ConvertPlaneToHorizontalMirrorQuad(instance);
            WoterReflectionMode activeMode = WoterVrcMirrorConfigurator.GetReflectionMode(waterMat);
            WoterVrcMirrorConfigurator.ConfigureSingleWaterObject(instance, waterMat, activeMode);
        }

        private static void BuildShorelineAndUnderwaterRamp(Transform parent, Material floorMat)
        {
            CreateBoxBlock(parent, "ShorelineDeck", new Bounds(new Vector3(0.0f, -1.20f, -5.5f), new Vector3(18.0f, 2.40f, 13.0f)), floorMat);
            GameObject ramp = CreateBoxBlock(
                parent, "WalkInUnderwaterRamp", new Bounds(new Vector3(0.0f, -1.32f, 4.8f), new Vector3(4.5f, 0.35f, 8.6f)), floorMat);
            ramp.transform.localRotation = Quaternion.Euler(16.7f, 0.0f, 0.0f);

            if (GameObject.Find("Floor") == null)
            {
                CreateBoxBlock(parent, "CausticSeabed", new Bounds(new Vector3(0.0f, SeabedLevelY - 0.1f, 0.0f), new Vector3(160.0f, 0.2f, 160.0f)), floorMat);
            }
        }

        private static void BuildSubmergedAndReflectionProps(Transform parent, Material floorMat, bool persistAssets)
        {
            Vector3[] sphereCoords =
            {
                new Vector3(-3.0f, -1.85f, 4.5f),
                new Vector3(3.2f, -1.05f, 6.2f),
                new Vector3(2.8f, -0.15f, 3.0f),
                new Vector3(-3.4f, -1.90f, 10.5f)
            };

            for (int i = 0; i < sphereCoords.Length; i++)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = $"SubmergedSphere_{i}";
                s.transform.SetParent(parent, false);
                s.transform.localPosition = sphereCoords[i];
                s.transform.localScale = Vector3.one * 1.15f;
                if (floorMat != null) s.GetComponent<Renderer>().sharedMaterial = floorMat;
            }

            Material archMat = WoterProjectorPrefabBuilder.GetOrCreateShowcaseMaterial(
                ShowcaseMatFolder, "WoterTerracottaArch.mat", new Color(0.92f, 0.48f, 0.22f, 1.0f), persistAssets);
            Material cyanGlass = WoterProjectorPrefabBuilder.GetOrCreateShowcaseMaterial(
                ShowcaseMatFolder, "WoterCyanGlass.mat", new Color(0.18f, 0.88f, 0.96f, 0.42f), persistAssets);
            Material amberGlass = WoterProjectorPrefabBuilder.GetOrCreateShowcaseMaterial(
                ShowcaseMatFolder, "WoterAmberGlass.mat", new Color(1.00f, 0.76f, 0.20f, 0.46f), persistAssets);

            CreateBoxBlock(parent, "ReflectionArch_Left", new Bounds(new Vector3(-4.2f, 1.6f, 13.5f), new Vector3(1.2f, 5.2f, 1.2f)), archMat);
            CreateBoxBlock(parent, "ReflectionArch_Right", new Bounds(new Vector3(4.2f, 1.6f, 13.5f), new Vector3(1.2f, 5.2f, 1.2f)), archMat);
            CreateBoxBlock(parent, "ReflectionArch_Lintel", new Bounds(new Vector3(0.0f, 4.4f, 13.5f), new Vector3(10.2f, 0.9f, 1.4f)), archMat);

            CreateBoxBlock(parent, "ShoreCyanGlassScreen", new Bounds(new Vector3(3.6f, 1.05f, 2.2f), new Vector3(2.2f, 2.3f, 0.10f)), cyanGlass);
            CreateBoxBlock(parent, "WadingAmberGlassScreen", new Bounds(new Vector3(-3.3f, 0.75f, 3.4f), new Vector3(2.0f, 2.2f, 0.10f)), amberGlass);
        }

        private static GameObject CreateBoxBlock(Transform parent, string name, Bounds box, Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = box.center;
            cube.transform.localScale = box.size;
            if (mat != null) cube.GetComponent<Renderer>().sharedMaterial = mat;
            return cube;
        }
    }
}
