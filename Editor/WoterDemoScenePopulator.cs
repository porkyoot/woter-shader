using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Populates the active Unity/VRChat scene with an interactive, walkable shoreline deck,
    /// gentle underwater walk-in ramp, caustic seabed, and linked WoterBodyPlane prefab instance.
    /// </summary>
    public static class WoterDemoScenePopulator
    {
        public const string ShowcaseRootName = "WoterLiveShowcase";
        public const float WaterLevelY = -0.15f;
        public const float SeabedLevelY = -2.40f;

        [MenuItem("Tools/WoterShoder/Populate Walkable Water Showcase in Active Scene")]
        public static void PopulateActiveSceneMenu()
        {
            PopulateActiveScene(saveScene: true);
        }

        public static void PopulateDefaultWorldSceneFromCli()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
            const string vrcScenePath = "Assets/Scenes/VRCDefaultWorldScene.unity";
            if (System.IO.File.Exists(vrcScenePath))
            {
                EditorSceneManager.OpenScene(vrcScenePath, OpenSceneMode.Single);
            }

            PopulateActiveScene(saveScene: true);
        }

        public static GameObject PopulateActiveScene(bool saveScene)
        {
            GameObject waterPrefab = WoterPrefabBuilder.BuildDefaultPackagePrefab();
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(
                pkgRoot + "/Materials/" + WoterPrefabBuilder.FloorMaterialFileName);

            GameObject existing = GameObject.Find(ShowcaseRootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            AdaptExistingSceneEnvironment(floorMat);

            GameObject root = new GameObject(ShowcaseRootName);
            SpawnLinkedWaterPlane(root.transform, waterPrefab);
            BuildShorelineAndUnderwaterRamp(root.transform, floorMat);
            BuildSubmergedReferenceProps(root.transform, floorMat);

            Scene active = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(active);
            if (saveScene && !string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.SaveScene(active);
            }

            return root;
        }

        private static void AdaptExistingSceneEnvironment(Material floorMat)
        {
            GameObject floor = GameObject.Find("Floor");
            if (floor != null)
            {
                floor.transform.position = new Vector3(0.0f, SeabedLevelY, 0.0f);
                Renderer r = floor.GetComponent<Renderer>();
                if (r != null && floorMat != null) r.sharedMaterial = floorMat;
            }

            GameObject dirLight = GameObject.Find("Directional Light");
            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.Euler(45.0f, 194.0f, 0.0f);
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(0.0f, 1.65f, -2.2f);
                mainCam.transform.rotation = Quaternion.Euler(16.0f, 0.0f, 0.0f);
            }
        }

        private static void SpawnLinkedWaterPlane(Transform parent, GameObject waterPrefab)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(waterPrefab, parent) as GameObject;
            if (instance == null)
            {
                instance = Object.Instantiate(waterPrefab, parent);
            }

            instance.name = "WoterBodyPlane";
            instance.transform.localPosition = new Vector3(0.0f, WaterLevelY, 0.0f);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = new Vector3(20.0f, 1.0f, 20.0f);
        }

        private static void BuildShorelineAndUnderwaterRamp(Transform parent, Material floorMat)
        {
            // Dry spawn shoreline deck (top face at Y = 0.0m, 15cm above water surface Y = -0.15m).
            CreateBoxBlock(parent, "ShorelineDeck", new Bounds(new Vector3(0.0f, -1.20f, -5.5f), new Vector3(18.0f, 2.40f, 13.0f)), floorMat);

            // Walk-in ramp descending smoothly from (Z = +0.8m, Y = 0.0m) down to (Z = +8.8m, Y = -2.4m).
            GameObject ramp = CreateBoxBlock(
                parent,
                "WalkInUnderwaterRamp",
                new Bounds(new Vector3(0.0f, -1.32f, 4.8f), new Vector3(4.5f, 0.35f, 8.6f)),
                floorMat);
            ramp.transform.localRotation = Quaternion.Euler(16.7f, 0.0f, 0.0f);

            // Fallback seabed slab in case scene had no 'Floor' object.
            if (GameObject.Find("Floor") == null)
            {
                CreateBoxBlock(parent, "CausticSeabed", new Bounds(new Vector3(0.0f, SeabedLevelY - 0.1f, 0.0f), new Vector3(160.0f, 0.2f, 160.0f)), floorMat);
            }
        }

        private static void BuildSubmergedReferenceProps(Transform parent, Material floorMat)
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

            CreatePillar(parent, "HalfSubmergedPillar_Left", new Vector3(-4.2f, -0.8f, 7.5f), floorMat);
            CreatePillar(parent, "HalfSubmergedPillar_Right", new Vector3(4.2f, -0.8f, 9.5f), floorMat);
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

        private static void CreatePillar(Transform parent, string name, Vector3 pos, Material mat)
        {
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.localPosition = pos;
            cyl.transform.localScale = new Vector3(0.9f, 1.9f, 0.9f);
            if (mat != null) cyl.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
