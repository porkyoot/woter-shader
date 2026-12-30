using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Builds the drop-in indoor pool Water Pattern Projector material (Materials/WoterPatternProjector.mat)
    /// and 12-triangle Depth Volume prefab (Prefabs/WoterPatternProjector.prefab), linked to WoterDirectional.mat.
    /// </summary>
    public static class WoterProjectorPrefabBuilder
    {
        public const string ProjectorMaterialFileName = "WoterPatternProjector.mat";
        public const string ProjectorPrefabFileName = "WoterPatternProjector.prefab";
        public const string DepthVolumeKeyword = "_PROJECTORMODE_DEPTHVOLUME";
        public const string SurfaceOverlayKeyword = "_PROJECTORMODE_SURFACEOVERLAY";

        [MenuItem("Tools/WoterShoder/Build Water Pattern Projector Prefab")]
        public static void BuildProjectorMenu()
        {
            WoterPrefabBuilder.BuildDefaultPackagePrefab();
        }

        public static GameObject BuildDefaultProjectorPackageAssets(string pkgRoot, Texture2D lut, Material surfaceMat)
        {
            Material projMat = CreateOrUpdateProjectorMaterial(
                pkgRoot + "/Materials/" + ProjectorMaterialFileName, lut, surfaceMat);
            return CreateOrUpdateProjectorPrefab(pkgRoot + "/Prefabs/" + ProjectorPrefabFileName, projMat);
        }

        public static Material CreateOrUpdateProjectorMaterial(string matAssetPath, Texture2D lut, Material surfaceMat)
        {
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.ProjectorShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("Shader '" + WoterCompanionMaterialLocator.ProjectorShaderName + "' not found.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "WoterPatternProjector" };
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                mat.shader = shader;
            }

            ApplyDefaultProjectorProperties(mat, lut);
            if (surfaceMat != null)
            {
                WoterCompanionMaterialLocator.WriteCompanionReference(mat, surfaceMat);
                WoterMaterialSyncService.SyncSharedSettings(surfaceMat, mat);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void ApplyDefaultProjectorProperties(Material mat, Texture2D lut)
        {
            if (mat == null) throw new ArgumentNullException(nameof(mat));
            LutBakeSettings cfg = LutBakeSettings.Default;
            if (lut != null) mat.SetTexture("_DistortionLUT", lut);

            mat.SetFloat("_WaterSurfaceY", WoterDemoScenePopulator.WaterLevelY);
            mat.SetColor("_CausticColor", new Color(0.58f, 0.88f, 1.00f, 1.0f));
            mat.SetFloat("_CausticIntensity", 0.72f);
            mat.SetFloat("_ChromaticDispersion", 0.0028f);
            mat.SetFloat("_HeightAttenuation", 0.075f);
            mat.SetFloat("_EdgeSoftness", 0.18f);
            mat.SetFloat("_NormalCutoff", 0.10f);
            mat.SetFloat("_IndoorBounceStrength", 0.35f);
            mat.SetFloat("_SunInfluence", 0.55f);
            mat.SetFloat("_LutMaxSlope", cfg.MaxEncodedSlope);
            mat.SetFloat("_LutMaxCaustic", cfg.MaxCausticIrradiance);
            mat.SetFloat("_WaveTiling", 0.24f);
            mat.SetFloat("_RippleStrength", 1.00f);
            mat.SetFloat("_WaterIOR", FluidOpticsAndViscosityMath.DefaultWaterIor);
            mat.SetFloat("_Viscosity", FluidOpticsAndViscosityMath.DefaultWaterViscosity);
            mat.SetFloat("_BasinDepth", 2.25f);
            mat.SetFloat("_EnableWind", 1.0f);
            mat.SetFloat("_WindAngleDeg", 28.0f);
            mat.SetFloat("_WaveSpeed", 1.00f);
            mat.SetFloat("_DynamicWaveStrength", 1.00f);
            mat.SetFloat(WoterMaterialSyncService.SyncLockProp, 1.0f);

            WoterMaterialSyncService.SetAnimationEnabled(mat, true);
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                mat, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            SetProjectorMode(mat, WoterProjectorMode.DepthVolume);
            WoterShadowsAccordionSection.SetShadowMode(mat, WoterShadowMode.Realtime);
            mat.enableInstancing = true;
        }

        public static WoterProjectorMode GetProjectorMode(Material mat)
        {
            if (mat == null) return WoterProjectorMode.DepthVolume;
            if (mat.IsKeywordEnabled(SurfaceOverlayKeyword)) return WoterProjectorMode.SurfaceOverlay;
            if (mat.HasProperty("_ProjectorMode") && mat.GetFloat("_ProjectorMode") >= 0.5f)
            {
                return WoterProjectorMode.SurfaceOverlay;
            }

            return WoterProjectorMode.DepthVolume;
        }

        public static void SetProjectorMode(Material mat, WoterProjectorMode mode)
        {
            if (mat == null) return;
            Undo.RecordObject(mat, "Set Water Pattern Projector Mode");
            bool isOverlay = mode == WoterProjectorMode.SurfaceOverlay;

            if (mat.HasProperty("_ProjectorMode")) mat.SetFloat("_ProjectorMode", isOverlay ? 1.0f : 0.0f);
            mat.DisableKeyword(DepthVolumeKeyword);
            mat.DisableKeyword(SurfaceOverlayKeyword);
            mat.EnableKeyword(isOverlay ? SurfaceOverlayKeyword : DepthVolumeKeyword);

            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", isOverlay ? (float)CullMode.Back : (float)CullMode.Front);
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", isOverlay ? (float)CompareFunction.LessEqual : (float)CompareFunction.GreaterEqual);
            EditorUtility.SetDirty(mat);
        }

        public static GameObject CreateOrUpdateProjectorPrefab(string prefabAssetPath, Material projectorMaterial)
        {
            if (projectorMaterial == null) throw new ArgumentNullException(nameof(projectorMaterial));
            string dir = Path.GetDirectoryName(prefabAssetPath);
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                Directory.CreateDirectory(dir);
            }

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "WoterPatternProjector";
            cube.layer = 2;
            cube.transform.localScale = new Vector3(10.0f, 5.0f, 10.0f);

            try
            {
                Collider col = cube.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);

                MeshRenderer renderer = cube.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = projectorMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(cube, prefabAssetPath, out bool ok);
                if (!ok || saved == null)
                {
                    throw new InvalidOperationException($"Failed to save projector prefab at '{prefabAssetPath}'.");
                }

                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cube);
            }
        }

        public static GameObject SpawnIndoorPoolPavilion(Transform parent, string pkgRoot, Material wallMat)
        {
            GameObject pavilion = new GameObject("IndoorPoolPavilion");
            pavilion.transform.SetParent(parent, false);

            CreateWallBlock(pavilion.transform, "PavilionWall_Left", new Bounds(new Vector3(-5.2f, 2.0f, 10.5f), new Vector3(0.4f, 4.4f, 8.4f)), wallMat);
            CreateWallBlock(pavilion.transform, "PavilionWall_Right", new Bounds(new Vector3(5.2f, 2.0f, 10.5f), new Vector3(0.4f, 4.4f, 8.4f)), wallMat);
            CreateWallBlock(pavilion.transform, "PavilionWall_Back", new Bounds(new Vector3(0.0f, 2.0f, 14.5f), new Vector3(10.8f, 4.4f, 0.4f)), wallMat);
            CreateWallBlock(pavilion.transform, "PavilionCeiling_Left", new Bounds(new Vector3(-3.3f, 4.25f, 10.5f), new Vector3(4.2f, 0.35f, 8.4f)), wallMat);
            CreateWallBlock(pavilion.transform, "PavilionCeiling_Right", new Bounds(new Vector3(3.3f, 4.25f, 10.5f), new Vector3(4.2f, 0.35f, 8.4f)), wallMat);
            CreateWallBlock(pavilion.transform, "PavilionCeiling_Back", new Bounds(new Vector3(0.0f, 4.25f, 13.0f), new Vector3(10.8f, 0.35f, 3.4f)), wallMat);
            CreateWallBlock(pavilion.transform, "PavilionColumn_Center", new Bounds(new Vector3(-2.4f, 1.9f, 11.8f), new Vector3(0.7f, 4.4f, 0.7f)), wallMat);

            GameObject projPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(pkgRoot + "/Prefabs/" + ProjectorPrefabFileName);
            if (projPrefab != null)
            {
                GameObject projInst = PrefabUtility.InstantiatePrefab(projPrefab, pavilion.transform) as GameObject;
                if (projInst == null) projInst = UnityEngine.Object.Instantiate(projPrefab, pavilion.transform);
                projInst.name = "IndoorPoolPatternProjector";
                projInst.transform.localPosition = new Vector3(0.0f, 2.04f, 10.44f);
                projInst.transform.localScale = new Vector3(10.32f, 4.34f, 8.04f);
            }

            Transform probeTf = parent != null ? parent.Find(WoterVrcMirrorConfigurator.ProbeChildName) : null;
            ReflectionProbe probe = probeTf != null ? probeTf.GetComponent<ReflectionProbe>() : null;
            if (probe != null)
            {
                // Match IndoorPoolPavilion walls (x in [-5.2,+5.2], z in [6.3,14.5]) tightly so box projection
                // locks 1:1 to real walls inside and fades cleanly to skybox outside on open water.
                probeTf.localPosition = new Vector3(0.0f, 0.25f, 10.4f);
                probe.center = new Vector3(0.0f, 1.85f, 0.0f);
                probe.size = new Vector3(10.6f, 4.8f, 8.6f);
            }

            return pavilion;
        }

        public static Material GetOrCreateShowcaseMaterial(string folder, string fileName, Color color, bool persist)
        {
            bool transparent = color.a < 0.99f;
            string assetPath = folder + "/" + fileName;
            Material mat = persist ? AssetDatabase.LoadAssetAtPath<Material>(assetPath) : null;
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard")) { name = Path.GetFileNameWithoutExtension(fileName) };
                if (persist && Directory.Exists("Assets"))
                {
                    Directory.CreateDirectory(folder);
                    AssetDatabase.ImportAsset(folder);
                    AssetDatabase.CreateAsset(mat, assetPath);
                }
            }

            mat.color = color;
            mat.SetFloat("_Glossiness", transparent ? 0.88f : 0.35f);
            if (transparent)
            {
                mat.SetFloat("_Mode", 3.0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.One);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            if (persist) EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateWallBlock(Transform parent, string name, Bounds box, Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = box.center;
            cube.transform.localScale = box.size;
            if (mat != null) cube.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
