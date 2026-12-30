using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Manages the default-locked synchronization of shared physical LUT, Wind, Tiling, Depth,
    /// Ripple, IOR, and Optional Animation (_WOTER_ANIMATION_ON) properties between linked Surface
    /// and Underwater Caustic materials.
    /// </summary>
    public static class WoterMaterialSyncService
    {
        public const string SyncLockProp = "_SyncWithCompanion";
        public const string EnableAnimationProp = "_EnableAnimation";
        public const string AnimationKeyword = "_WOTER_ANIMATION_ON";
        public const string LutTextureProp = "_DistortionLUT";

        private static readonly string[] SharedFloatProperties =
        {
            "_LutMaxSlope",
            "_WaveTiling",
            "_RippleStrength",
            "_EnableWind",
            "_WindAngleDeg",
            "_BasinDepth",
            "_WaterIOR",
            "_WaveSpeed"
        };

        public static bool IsSyncLocked(Material material)
        {
            if (material == null) return false;
            if (!material.HasProperty(SyncLockProp)) return true;
            return material.GetFloat(SyncLockProp) >= 0.5f;
        }

        public static void SetSyncLocked(Material material, bool locked)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Toggle Woter Companion Sync Lock");
            if (material.HasProperty(SyncLockProp))
            {
                material.SetFloat(SyncLockProp, locked ? 1.0f : 0.0f);
            }

            EditorUtility.SetDirty(material);

            Material companion = WoterCompanionMaterialLocator.ResolveCompanion(material);
            if (companion == null) return;

            Undo.RecordObject(companion, "Toggle Woter Companion Sync Lock");
            if (companion.HasProperty(SyncLockProp))
            {
                companion.SetFloat(SyncLockProp, locked ? 1.0f : 0.0f);
            }

            EditorUtility.SetDirty(companion);
            if (locked)
            {
                SyncSharedSettings(material, companion);
            }
        }

        public static bool IsAnimationEnabled(Material material)
        {
            if (material == null) return false;
            if (material.IsKeywordEnabled(AnimationKeyword)) return true;
            return material.HasProperty(EnableAnimationProp) && material.GetFloat(EnableAnimationProp) >= 0.5f;
        }

        public static void SetAnimationEnabled(Material material, bool enabled)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Toggle Woter Wave Animation");
            if (material.HasProperty(EnableAnimationProp))
            {
                material.SetFloat(EnableAnimationProp, enabled ? 1.0f : 0.0f);
            }

            if (enabled)
            {
                material.EnableKeyword(AnimationKeyword);
            }
            else
            {
                material.DisableKeyword(AnimationKeyword);
            }

            EditorUtility.SetDirty(material);
        }

        public static void SyncSharedSettings(Material source, Material target)
        {
            if (source == null || target == null || source == target) return;
            Undo.RecordObject(target, "Sync Woter Shared LUT and Wind Settings");

            if (source.HasProperty(LutTextureProp) && target.HasProperty(LutTextureProp))
            {
                target.SetTexture(LutTextureProp, source.GetTexture(LutTextureProp));
            }

            for (int i = 0; i < SharedFloatProperties.Length; i++)
            {
                string prop = SharedFloatProperties[i];
                if (source.HasProperty(prop) && target.HasProperty(prop))
                {
                    target.SetFloat(prop, source.GetFloat(prop));
                }
            }

            SetAnimationEnabled(target, IsAnimationEnabled(source));
            EditorUtility.SetDirty(target);
        }

        public static bool AreSharedSettingsSynced(Material first, Material second)
        {
            if (first == null || second == null) return false;
            if (IsAnimationEnabled(first) != IsAnimationEnabled(second)) return false;
            return HasSameLutTexture(first, second) && HaveSameSharedFloats(first, second);
        }

        public static bool PropagateIfLocked(Material editedMaterial)
        {
            if (!IsSyncLocked(editedMaterial)) return false;

            if (WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(editedMaterial))
            {
                System.Collections.Generic.List<Material> dependents =
                    WoterCompanionMaterialLocator.ResolveAllDependentMaterials(editedMaterial);
                bool anySynced = false;
                for (int i = 0; i < dependents.Count; i++)
                {
                    if (IsSyncLocked(dependents[i]))
                    {
                        SyncSharedSettings(editedMaterial, dependents[i]);
                        anySynced = true;
                    }
                }

                return anySynced;
            }

            Material surface = WoterCompanionMaterialLocator.ResolveCompanion(editedMaterial);
            if (surface == null || surface == editedMaterial) return false;
            SyncSharedSettings(editedMaterial, surface);
            PropagateSurfaceToOtherDependents(surface, editedMaterial);
            return true;
        }

        private static void PropagateSurfaceToOtherDependents(Material surface, Material origin)
        {
            if (!IsSyncLocked(surface)) return;
            System.Collections.Generic.List<Material> dependents =
                WoterCompanionMaterialLocator.ResolveAllDependentMaterials(surface);
            for (int i = 0; i < dependents.Count; i++)
            {
                if (dependents[i] != origin && IsSyncLocked(dependents[i]))
                {
                    SyncSharedSettings(surface, dependents[i]);
                }
            }
        }

        private static bool HasSameLutTexture(Material first, Material second)
        {
            if (!first.HasProperty(LutTextureProp) || !second.HasProperty(LutTextureProp)) return true;
            return first.GetTexture(LutTextureProp) == second.GetTexture(LutTextureProp);
        }

        private static bool HaveSameSharedFloats(Material first, Material second)
        {
            for (int i = 0; i < SharedFloatProperties.Length; i++)
            {
                string prop = SharedFloatProperties[i];
                if (!first.HasProperty(prop) || !second.HasProperty(prop)) continue;
                if (Mathf.Abs(first.GetFloat(prop) - second.GetFloat(prop)) > 1e-4f) return false;
            }

            return true;
        }
    }
}
