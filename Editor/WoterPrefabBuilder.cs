using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Builds and updates the canonical water body material (Materials/WoterDirectional.mat)
    /// and drop-in collider-free water surface plane prefab (Prefabs/WoterBodyPlane.prefab).
    /// </summary>
    public static class WoterPrefabBuilder
    {
        public const string MaterialFileName = "WoterDirectional.mat";
        public const string FloorMaterialFileName = "WoterCausticFloor.mat";
        public const string PrefabFileName = "WoterBodyPlane.prefab";

        [MenuItem("Tools/WoterShoder/Build Water Body Plane Prefab")]
        public static void BuildDefaultMenu()
        {
            BuildDefaultPackagePrefab();
        }

        public static GameObject BuildDefaultPackagePrefab()
        {
            string pkgRoot = ResolvePackageAssetRoot();
            Texture2D lut = EnsureLutLoaded(pkgRoot);
            Material mat = CreateOrUpdateWaterMaterial(pkgRoot + "/Materials/" + MaterialFileName, lut);
            Material floorMat = CreateOrUpdateCausticFloorMaterial(pkgRoot + "/Materials/" + FloorMaterialFileName, lut);
            WoterCompanionMaterialLocator.LinkCompanionPair(mat, floorMat);
            WoterMaterialSyncService.SetSyncLocked(mat, true);
            WoterMaterialSyncService.SyncSharedSettings(mat, floorMat);
            WoterProjectorPrefabBuilder.BuildDefaultProjectorPackageAssets(pkgRoot, lut, mat);
            if (WoterEnvironmentColorBaker.IsAutoBakeEnabled(mat))
            {
                WoterEnvironmentColorBaker.BakeFromActiveScene(mat, recordUndo: false);
            }
            GameObject prefab = CreateOrUpdatePlanePrefab(pkgRoot + "/Prefabs/" + PrefabFileName, mat);
            AssetDatabase.SaveAssets();
            Debug.Log($"[WoterShoder] Built water materials and plane prefab under {pkgRoot}");
            return prefab;
        }

        public static string ResolvePackageAssetRoot()
        {
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName);
            string shaderPath = shader != null ? AssetDatabase.GetAssetPath(shader) : string.Empty;
            if (!string.IsNullOrEmpty(shaderPath))
            {
                string shaderDir = Path.GetDirectoryName(shaderPath) ?? string.Empty;
                return (Path.GetDirectoryName(shaderDir) ?? "Assets").Replace('\\', '/');
            }

            return "Packages/is.pig.woter-shoder";
        }

        public static Material CreateOrUpdateWaterMaterial(string matAssetPath, Texture2D lut)
        {
            EnsureParentFolderExists(matAssetPath);
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("Shader '" + WoterCompanionMaterialLocator.SurfaceShaderName + "' not found.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "WoterDirectional" };
                ApplyDefaultWaterProperties(mat, lut);
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                mat.shader = shader;
                ApplyDefaultWaterProperties(mat, lut);
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        public static Material CreateOrUpdateCausticFloorMaterial(string matAssetPath, Texture2D lut)
        {
            EnsureParentFolderExists(matAssetPath);
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.CausticFloorShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("Shader '" + WoterCompanionMaterialLocator.CausticFloorShaderName + "' not found.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "WoterCausticFloor" };
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                mat.shader = shader;
            }

            LutBakeSettings cfg = LutBakeSettings.Default;
            if (lut != null) mat.SetTexture("_DistortionLUT", lut);
            mat.SetFloat("_LutMaxSlope", cfg.MaxEncodedSlope);
            mat.SetFloat("_LutMaxCaustic", cfg.MaxCausticIrradiance);
            mat.SetFloat("_WaveTiling", 0.24f);
            mat.SetFloat("_RippleStrength", 1.00f);
            mat.SetFloat("_WaterIOR", FluidOpticsAndViscosityMath.DefaultWaterIor);
            mat.SetFloat("_Viscosity", FluidOpticsAndViscosityMath.DefaultWaterViscosity);
            mat.SetFloat("_WaveSpeed", 1.00f);
            mat.SetFloat("_BasinDepth", 2.25f);
            mat.SetFloat("_EnableWind", 1.0f);
            mat.SetFloat("_WindAngleDeg", 28.0f);
            mat.SetFloat("_WaterSurfaceY", -0.15f);
            mat.SetFloat("_CausticIntensity", 0.92f);
            mat.SetFloat("_ChromaticDispersion", 0.0018f);
            mat.SetFloat("_DynamicWaveStrength", 1.00f);
            mat.SetFloat(WoterMaterialSyncService.SyncLockProp, 1.0f);
            WoterMaterialSyncService.SetAnimationEnabled(mat, true);
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                mat, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            WoterShadowsAccordionSection.SetShadowMode(mat, WoterShadowMode.Realtime);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject CreateOrUpdatePlanePrefab(string prefabAssetPath, Material waterMaterial)
        {
            if (waterMaterial == null) throw new ArgumentNullException(nameof(waterMaterial));
            EnsureParentFolderExists(prefabAssetPath);

            GameObject tempPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            tempPlane.name = "WoterBodyPlane";
            try
            {
                Collider col = tempPlane.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }

                MeshRenderer renderer = tempPlane.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = waterMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempPlane, prefabAssetPath, out bool success);
                if (!success || saved == null)
                {
                    throw new InvalidOperationException($"Failed to save prefab at '{prefabAssetPath}'.");
                }

                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempPlane);
            }
        }

        public static void ApplyDefaultWaterProperties(Material mat, Texture2D lut)
        {
            if (mat == null) throw new ArgumentNullException(nameof(mat));
            LutBakeSettings cfg = LutBakeSettings.Default;
            if (lut != null) mat.SetTexture("_DistortionLUT", lut);
            mat.SetFloat("_LutMaxSlope", cfg.MaxEncodedSlope);
            mat.SetFloat("_WaveTiling", 0.24f);
            mat.SetFloat("_RippleStrength", 1.00f);
            mat.SetFloat("_WaveSpeed", 1.00f);
            mat.SetFloat("_BasinDepth", 2.25f);
            mat.SetFloat("_EnableWind", 1.0f);
            mat.SetFloat("_WindAngleDeg", 28.0f);
            mat.SetFloat("_OrbitalWarp", 1.00f);
            mat.SetFloat(WoterEnvironmentColorBaker.AutoEnvColorsProp, 1.0f);
            mat.SetFloat("_WaterIOR", FluidOpticsAndViscosityMath.DefaultWaterIor);
            mat.SetFloat("_Viscosity", FluidOpticsAndViscosityMath.DefaultWaterViscosity);
            mat.SetFloat("_OpticalDepth", 0.20f);
            mat.SetColor("_DownColor", new Color(0.03f, 0.30f, 0.40f, 0.20f));
            mat.SetColor("_OutColor", new Color(0.07f, 0.32f, 0.56f, 0.90f));
            mat.SetColor("_HorizonSkyColor", new Color(0.48f, 0.72f, 0.93f, 1.0f));
            mat.SetColor("_ZenithSkyColor", new Color(0.18f, 0.42f, 0.74f, 1.0f));
            mat.SetColor("_CrestScatterColor", new Color(0.10f, 0.52f, 0.62f, 1.0f));
            mat.SetFloat("_EnableBoxProjection", 1.0f);
            mat.SetFloat("_ReflectionIntensity", 1.0f);
            mat.SetFloat("_MirrorDistortion", 0.032f);
            mat.SetFloat("_DynamicWaveStrength", 1.00f);
            mat.SetFloat("_DynamicVertexHeight", 0.14f);
            mat.SetFloat("_Cull", 0.0f);
            mat.SetFloat(WoterMaterialSyncService.SyncLockProp, 1.0f);
            WoterMaterialSyncService.SetAnimationEnabled(mat, true);
            WoterMaterialSyncService.SetKeywordToggleEnabled(
                mat, WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword, true);
            WoterVrcMirrorConfigurator.SetReflectionMode(mat, WoterReflectionMode.Probes);
            WoterShadowsAccordionSection.SetShadowMode(mat, WoterShadowMode.Realtime);
            mat.enableInstancing = true;
        }

        private static Texture2D EnsureLutLoaded(string pkgRoot)
        {
            string lutPath = pkgRoot + "/Textures/" + WoterDistortionLutBaker.DefaultLutFileName;
            Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(lutPath);
            if (lut == null)
            {
                lut = WoterDistortionLutBaker.BakeToAssetPath(lutPath, LutBakeSettings.Default);
            }

            return lut;
        }

        private static void EnsureParentFolderExists(string assetPath)
        {
            string physicalPath = ResolvePhysicalPath(assetPath);
            string dir = Path.GetDirectoryName(physicalPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static string ResolvePhysicalPath(string assetPath)
        {
            UnityEditor.PackageManager.PackageInfo pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (pkg != null)
            {
                string prefix = "Packages/" + pkg.name + "/";
                if (assetPath.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return Path.Combine(pkg.resolvedPath, assetPath.Substring(prefix.Length));
                }
            }

            return Path.GetFullPath(assetPath);
        }
    }
}
