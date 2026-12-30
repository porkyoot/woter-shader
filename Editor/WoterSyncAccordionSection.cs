using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Testable snapshot of a material's companion link and shared-property sync state.
    /// </summary>
    public readonly struct WoterSyncStatus
    {
        public Material Companion { get; }
        public bool IsLocked { get; }
        public bool IsSynced { get; }

        public WoterSyncStatus(Material companion, bool isLocked, bool isSynced)
        {
            Companion = companion;
            IsLocked = isLocked;
            IsSynced = isSynced;
        }
    }

    /// <summary>
    /// Renders the top Surface &lt;-&gt; Underwater Sync Link accordion card with a default-ON lock toggle,
    /// companion Material picker, live drift detection, and 1-click scene water-level alignment.
    /// </summary>
    public static class WoterSyncAccordionSection
    {
        public static WoterSyncStatus EvaluateStatus(Material activeMaterial)
        {
            if (activeMaterial == null)
            {
                return new WoterSyncStatus(null, false, false);
            }

            bool locked = WoterMaterialSyncService.IsSyncLocked(activeMaterial);
            Material companion = WoterCompanionMaterialLocator.ResolveCompanion(activeMaterial);
            bool synced = companion != null && WoterMaterialSyncService.AreSharedSettingsSynced(activeMaterial, companion);
            return new WoterSyncStatus(companion, locked, synced);
        }

        public static void DrawInspector(
            MaterialEditor materialEditor,
            MaterialProperty[] properties,
            string shaderTag,
            IReadOnlyList<WoterFeatureSectionSpec> sections)
        {
            Material activeMat = materialEditor.target as Material;
            ReconcileAnimationKeyword(activeMat);

            materialEditor.SetDefaultGUIWidths();
            DrawSyncCard(shaderTag, activeMat);

            bool changed = WoterAccordionDrawer.DrawFeatureSections(materialEditor, properties, shaderTag, sections);
            if (changed && activeMat != null)
            {
                WoterMaterialSyncService.PropagateIfLocked(activeMat);
            }
        }

        public static void DrawSyncCard(string shaderTag, Material activeMat)
        {
            if (activeMat == null) return;
            WoterSyncStatus status = EvaluateStatus(activeMat);
            string stateKey = WoterAccordionDrawer.BuildStateKey(shaderTag, "companion_sync");
            bool isProjector = activeMat.shader != null && activeMat.shader.name == WoterCompanionMaterialLocator.ProjectorShaderName;
            string syncScope = isProjector ? "Surface <-> Projector Sync" : "Surface <-> Underwater Sync";
            string headerTitle = status.IsLocked ? (syncScope + " (Locked)") : (syncScope + " (Unlocked)");

            bool nextLocked = WoterAccordionDrawer.DrawToggleCard(stateKey, headerTitle, status.IsLocked, () =>
            {
                DrawCompanionPickerAndStatus(activeMat, status);
            });

            if (nextLocked != status.IsLocked)
            {
                WoterMaterialSyncService.SetSyncLocked(activeMat, nextLocked);
            }
        }

        private static void DrawCompanionPickerAndStatus(Material activeMat, WoterSyncStatus status)
        {
            bool isSurface = WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(activeMat);
            string pickerLabel = isSurface ? "Linked Underwater Material" : "Linked Surface Material";

            EditorGUI.BeginChangeCheck();
            Material picked = (Material)EditorGUILayout.ObjectField(
                pickerLabel, status.Companion, typeof(Material), allowSceneObjects: false);
            if (EditorGUI.EndChangeCheck() && picked != status.Companion)
            {
                ApplyPickedCompanion(activeMat, picked, isSurface);
                status = EvaluateStatus(activeMat);
            }

            if (status.Companion == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a companion Woter material above to synchronize Distortion LUT, Wind Angle, Tiling, Basin Depth, Ripple, IOR, and Animation.",
                    MessageType.Warning);
                return;
            }

            string msg = status.IsSynced
                ? "Synced: LUT, Wind Angle, Tiling, Depth, Ripple, IOR & Animation match across Surface and Underwater."
                : "Shared LUT or Wind settings differ from companion. Click below or re-lock to synchronize.";
            EditorGUILayout.HelpBox(msg, status.IsSynced ? MessageType.Info : MessageType.Warning);
            DrawSyncButtons(activeMat, status.Companion, isSurface);
        }

        private static void ApplyPickedCompanion(Material activeMat, Material picked, bool activeIsSurface)
        {
            if (picked == null)
            {
                WoterCompanionMaterialLocator.WriteCompanionReference(activeMat, null);
                return;
            }

            bool validTarget = activeIsSurface
                ? WoterCompanionMaterialLocator.IsCausticFloorMaterial(picked)
                : WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(picked);
            if (!validTarget)
            {
                Debug.LogWarning($"[WoterShoder] '{picked.name}' does not use the complementary Woter shader.");
                return;
            }

            WoterCompanionMaterialLocator.LinkCompanionPair(activeMat, picked);
            if (WoterMaterialSyncService.IsSyncLocked(activeMat))
            {
                WoterMaterialSyncService.SyncSharedSettings(activeMat, picked);
            }
        }

        private static void DrawSyncButtons(Material activeMat, Material companion, bool activeIsSurface)
        {
            Material floorMat = activeIsSurface ? companion : activeMat;
            Material surfaceMat = activeIsSurface ? activeMat : companion;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Sync Shared Settings Now"))
                {
                    WoterMaterialSyncService.SyncSharedSettings(activeMat, companion);
                }

                if (floorMat != null && GUILayout.Button("Sync Water Y from Scene"))
                {
                    WoterCompanionMaterialLocator.TrySyncWaterSurfaceYFromScene(floorMat, surfaceMat);
                }
            }
        }

        private static void ReconcileAnimationKeyword(Material mat)
        {
            if (mat == null || !mat.HasProperty(WoterMaterialSyncService.EnableAnimationProp)) return;
            bool propEnabled = mat.GetFloat(WoterMaterialSyncService.EnableAnimationProp) >= 0.5f;
            bool kwEnabled = mat.IsKeywordEnabled(WoterMaterialSyncService.AnimationKeyword);
            if (propEnabled != kwEnabled)
            {
                WoterMaterialSyncService.SetAnimationEnabled(mat, propEnabled);
            }
        }
    }
}
