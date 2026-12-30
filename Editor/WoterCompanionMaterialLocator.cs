using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Persists and resolves companion Surface Water (DirectionalTint), Underwater Caustic
    /// (UnderwaterCausticFloor), and Wall/Ceiling Pattern Projector (WaterPatternProjector) Material links.
    /// </summary>
    public static class WoterCompanionMaterialLocator
    {
        public const string SurfaceShaderName = "Etoile/WoterShoder/DirectionalTint";
        public const string CausticFloorShaderName = "Etoile/WoterShoder/UnderwaterCausticFloor";
        public const string ProjectorShaderName = "Etoile/WoterShoder/WaterPatternProjector";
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
                if (!string.IsNullOrEmpty(path)) guid = AssetDatabase.AssetPathToGUID(path);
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

        public static List<Material> ResolveAllDependentMaterials(Material surfaceMaterial)
        {
            List<Material> results = new List<Material>();
            if (!IsSurfaceWaterMaterial(surfaceMaterial)) return results;

            Material floor = ResolveCompanion(surfaceMaterial);
            if (floor != null) results.Add(floor);

            Material projector = AutoDiscoverCompanion(surfaceMaterial, ProjectorShaderName);
            if (projector != null && !results.Contains(projector)) results.Add(projector);
            return results;
        }

        public static bool TrySyncWaterSurfaceYFromScene(Material targetMat, Material linkedSurface)
        {
            if (targetMat == null || !targetMat.HasProperty("_WaterSurfaceY")) return false;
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

                if (bestMatch == null && IsSurfaceWaterMaterial(r.sharedMaterial)) bestMatch = r;
            }

            if (bestMatch == null) return false;
            Undo.RecordObject(targetMat, "Sync Water Surface Y from Scene");
            targetMat.SetFloat("_WaterSurfaceY", bestMatch.transform.position.y);
            EditorUtility.SetDirty(targetMat);
            return true;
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

        private static Material AutoDiscoverCompanion(Material source, string expectedShader)
        {
            string srcPath = AssetDatabase.GetAssetPath(source);
            string folder = string.IsNullOrEmpty(srcPath) ? string.Empty : (Path.GetDirectoryName(srcPath) ?? string.Empty).Replace('\\', '/');
            Material sibling = FindSiblingMaterialByShader(folder, source, expectedShader);
            if (sibling != null) return sibling;

            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            string fallbackFile = WoterPrefabBuilder.MaterialFileName;
            if (expectedShader == CausticFloorShaderName) fallbackFile = WoterPrefabBuilder.FloorMaterialFileName;
            else if (expectedShader == ProjectorShaderName) fallbackFile = WoterProjectorPrefabBuilder.ProjectorMaterialFileName;
            return AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + fallbackFile);
        }

        private static Material FindSiblingMaterialByShader(string folder, Material exclude, string expectedShader)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            string[] siblingGuids = AssetDatabase.FindAssets("t:Material", new[] { folder });
            for (int i = 0; i < siblingGuids.Length; i++)
            {
                Material candidate = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(siblingGuids[i]));
                if (candidate != null && candidate != exclude && candidate.shader != null && candidate.shader.name == expectedShader)
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
