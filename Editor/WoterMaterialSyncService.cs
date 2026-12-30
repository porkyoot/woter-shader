using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Manages the default-locked synchronization of shared physical LUT, Wind, Tiling, Depth,
    /// Ripple, IOR, Optional Animation (_WOTER_ANIMATION_ON), and Dynamic Waves (_WOTER_DYNAMIC_DISPLACEMENT_ON)
    /// between linked Surface, Underwater Caustic Floor, and Indoor Pool Pattern Projector materials.
    /// </summary>
    public static class WoterMaterialSyncService
    {
        public const string SyncLockProp = "_SyncWithCompanion";
        public const string EnableAnimationProp = "_EnableAnimation";
        public const string AnimationKeyword = "_WOTER_ANIMATION_ON";
        public const string EnableDynamicWavesProp = "_EnableDynamicWaves";
        public const string DynamicWavesKeyword = "_WOTER_DYNAMIC_DISPLACEMENT_ON";
        public const string LutTextureProp = "_DistortionLUT";

        public static bool IsSyncLocked(Material material)
        {
            if (material == null) return false;
            return !material.HasProperty(SyncLockProp) || material.GetFloat(SyncLockProp) >= 0.5f;
        }

        public static void SetSyncLocked(Material material, bool locked)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Toggle Woter Companion Sync Lock");
            if (material.HasProperty(SyncLockProp)) material.SetFloat(SyncLockProp, locked ? 1.0f : 0.0f);
            EditorUtility.SetDirty(material);

            Material companion = WoterCompanionMaterialLocator.ResolveCompanion(material);
            if (companion == null) return;

            Undo.RecordObject(companion, "Toggle Woter Companion Sync Lock");
            if (companion.HasProperty(SyncLockProp)) companion.SetFloat(SyncLockProp, locked ? 1.0f : 0.0f);
            EditorUtility.SetDirty(companion);
            if (locked) SyncSharedSettings(material, companion);
        }

        public static bool IsKeywordToggleEnabled(Material material, string propName, string keyword)
        {
            if (material == null) return false;
            if (material.IsKeywordEnabled(keyword)) return true;
            return material.HasProperty(propName) && material.GetFloat(propName) >= 0.5f;
        }

        public static void SetKeywordToggleEnabled(Material material, string propName, string keyword, bool enabled)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Toggle Woter Shader Feature");
            if (material.HasProperty(propName)) material.SetFloat(propName, enabled ? 1.0f : 0.0f);
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
            EditorUtility.SetDirty(material);
        }

        public static bool IsAnimationEnabled(Material material)
        {
            return IsKeywordToggleEnabled(material, EnableAnimationProp, AnimationKeyword);
        }

        public static void SetAnimationEnabled(Material material, bool enabled)
        {
            SetKeywordToggleEnabled(material, EnableAnimationProp, AnimationKeyword, enabled);
        }

        public static void SyncSharedSettings(Material source, Material target)
        {
            if (source == null || target == null || source == target) return;
            Undo.RecordObject(target, "Sync Woter Shared LUT and Wind Settings");

            if (WoterMaterialSyncRules.BothHave(source, target, LutTextureProp))
            {
                target.SetTexture(LutTextureProp, source.GetTexture(LutTextureProp));
            }

            string[] floats = WoterMaterialSyncRules.SharedFloatProperties;
            for (int i = 0; i < floats.Length; i++)
            {
                if (WoterMaterialSyncRules.BothHave(source, target, floats[i]))
                {
                    target.SetFloat(floats[i], source.GetFloat(floats[i]));
                }
            }

            WoterMaterialSyncRules.KeywordToggleSpec[] toggles = WoterMaterialSyncRules.SharedKeywordToggles;
            for (int i = 0; i < toggles.Length; i++)
            {
                WoterMaterialSyncRules.KeywordToggleSpec toggle = toggles[i];
                if (!WoterMaterialSyncRules.BothHave(source, target, toggle.Prop)) continue;
                SetKeywordToggleEnabled(
                    target, toggle.Prop, toggle.Keyword, IsKeywordToggleEnabled(source, toggle.Prop, toggle.Keyword));
            }

            EditorUtility.SetDirty(target);
        }

        public static bool AreSharedSettingsSynced(Material first, Material second)
        {
            if (first == null || second == null) return false;
            if (WoterMaterialSyncRules.BothHave(first, second, LutTextureProp)
                && first.GetTexture(LutTextureProp) != second.GetTexture(LutTextureProp))
            {
                return false;
            }

            return WoterMaterialSyncRules.AreKeywordTogglesEqual(first, second)
                && WoterMaterialSyncRules.AreSharedFloatsEqual(first, second);
        }

        public static bool PropagateIfLocked(Material editedMaterial)
        {
            if (!IsSyncLocked(editedMaterial)) return false;

            if (WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(editedMaterial))
            {
                return SyncAllLockedDependents(editedMaterial, null);
            }

            Material surface = WoterCompanionMaterialLocator.ResolveCompanion(editedMaterial);
            if (surface == null || surface == editedMaterial) return false;
            SyncSharedSettings(editedMaterial, surface);
            if (IsSyncLocked(surface)) SyncAllLockedDependents(surface, editedMaterial);
            return true;
        }

        private static bool SyncAllLockedDependents(Material surface, Material skip)
        {
            System.Collections.Generic.List<Material> dependents =
                WoterCompanionMaterialLocator.ResolveAllDependentMaterials(surface);
            bool anySynced = false;
            for (int i = 0; i < dependents.Count; i++)
            {
                Material dep = dependents[i];
                if (dep == skip || !IsSyncLocked(dep)) continue;
                SyncSharedSettings(surface, dep);
                anySynced = true;
            }

            return anySynced;
        }
    }
}
