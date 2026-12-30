using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Persists and resolves companion Surface Water (DirectionalTint) and Underwater Caustic
    /// (UnderwaterCausticFloor) Material pairs via embedded 128-bit GUID properties and sibling fallback.
    /// </summary>
    public static class WoterCompanionMaterialLocator
    {
        public const string SurfaceShaderName = "Etoile/WoterShoder/DirectionalTint";
        public const string CausticFloorShaderName = "Etoile/WoterShoder/UnderwaterCausticFloor";
        public const string GuidLowProp = "_CompanionGuidA";
        public const string GuidHighProp = "_CompanionGuidB";

        public static bool IsSurfaceWaterMaterial(Material mat)
        {
            return mat != null && mat.shader != null && mat.shader.name == SurfaceShaderName;
        }

        public static bool IsCausticFloorMaterial(Material mat)
        {
            return mat != null && mat.shader != null && mat.shader.name == CausticFloorShaderName;
        }

        public static void LinkCompanionPair(Material first, Material second)
        {
            WriteCompanionReference(first, second);
            WriteCompanionReference(second, first);
        }

        public static void WriteCompanionReference(Material owner, Material target)
        {
            if (owner == null) return;
            string guid = string.Empty;
            if (target != null)
            {
                string path = AssetDatabase.GetAssetPath(target);
                if (!string.IsNullOrEmpty(path))
                {
                    guid = AssetDatabase.AssetPathToGUID(path);
                }
            }

            Undo.RecordObject(owner, "Link Woter Companion Material");
            EncodedGuidVectors encoded = WoterGuidCodec.Encode(guid);
            owner.SetVector(GuidLowProp, encoded.Low);
            owner.SetVector(GuidHighProp, encoded.High);
            EditorUtility.SetDirty(owner);
        }

        public static Material ResolveCompanion(Material source)
        {
            if (source == null || source.shader == null) return null;
            string expectedShader = IsSurfaceWaterMaterial(source) ? CausticFloorShaderName : SurfaceShaderName;
            Material explicitLinked = TryResolveExplicitGuid(source, expectedShader);
            return explicitLinked != null ? explicitLinked : AutoDiscoverCompanion(source, expectedShader);
        }

        private static Material TryResolveExplicitGuid(Material source, string expectedShader)
        {
            if (!source.HasProperty(GuidLowProp) || !source.HasProperty(GuidHighProp)) return null;
            string guid = WoterGuidCodec.Decode(source.GetVector(GuidLowProp), source.GetVector(GuidHighProp));
            if (string.IsNullOrEmpty(guid)) return null;

            string linkedPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(linkedPath)) return null;

            Material linked = AssetDatabase.LoadAssetAtPath<Material>(linkedPath);
            bool matches = linked != null && linked != source && linked.shader != null && linked.shader.name == expectedShader;
            return matches ? linked : null;
        }

        public static bool TrySyncWaterSurfaceYFromScene(Material floorMat, Material linkedSurface)
        {
            if (floorMat == null || !floorMat.HasProperty("_WaterSurfaceY")) return false;
            Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            Renderer bestMatch = null;

            foreach (Renderer r in renderers)
            {
                if (r == null || r.sharedMaterial == null) continue;
                if (linkedSurface != null && r.sharedMaterial == linkedSurface)
                {
                    bestMatch = r;
                    break;
                }

                if (bestMatch == null && IsSurfaceWaterMaterial(r.sharedMaterial))
                {
                    bestMatch = r;
                }
            }

            if (bestMatch == null) return false;
            Undo.RecordObject(floorMat, "Sync Water Surface Y from Scene");
            floorMat.SetFloat("_WaterSurfaceY", bestMatch.transform.position.y);
            EditorUtility.SetDirty(floorMat);
            return true;
        }

        private static Material AutoDiscoverCompanion(Material source, string expectedShader)
        {
            string srcPath = AssetDatabase.GetAssetPath(source);
            if (!string.IsNullOrEmpty(srcPath))
            {
                string folder = (Path.GetDirectoryName(srcPath) ?? string.Empty).Replace('\\', '/');
                if (!string.IsNullOrEmpty(folder))
                {
                    string[] siblingGuids = AssetDatabase.FindAssets("t:Material", new[] { folder });
                    foreach (string g in siblingGuids)
                    {
                        Material candidate = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                        if (candidate != null && candidate != source && candidate.shader != null && candidate.shader.name == expectedShader)
                        {
                            return candidate;
                        }
                    }
                }
            }

            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            string fallbackFile = expectedShader == CausticFloorShaderName
                ? WoterPrefabBuilder.FloorMaterialFileName
                : WoterPrefabBuilder.MaterialFileName;
            return AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + fallbackFile);
        }
    }
}
