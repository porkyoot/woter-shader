using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Inspector accordion & keyword manager for WoterShoder's 4 shadow modes:
    /// Off, Realtime, Baked (1-tap soft penumbra + baked lights, 0.00 ms runtime), and Realtime + Baked.
    /// </summary>
    public static class WoterShadowsAccordionSection
    {
        public const string ShadowModeProp = "_ShadowMode";
        public const string BakedShadowMapProp = "_BakedShadowMap";
        public const string BakedShadowBoundsProp = "_BakedShadowBounds";
        public const string OffKeyword = "_SHADOWMODE_OFF";
        public const string RealtimeKeyword = "_SHADOWMODE_REALTIME";
        public const string BakedKeyword = "_SHADOWMODE_BAKED";
        public const string HybridKeyword = "_SHADOWMODE_REALTIMEANDBAKED";

        private static readonly string[] ModeLabels =
        {
            "Off (0 Shadow Taps)",
            "Realtime Shadows (Live Sun & Dynamic Objects)",
            "Baked Lights & Soft Shadows (Best Fidelity & Low-End PC FPS)",
            "Realtime + Baked Hybrid (Baked Penumbra + Live Avatars)"
        };

        public static WoterShadowMode GetShadowMode(Material mat)
        {
            if (mat == null) return WoterShadowMode.Realtime;
            if (mat.IsKeywordEnabled(OffKeyword)) return WoterShadowMode.Off;
            if (mat.IsKeywordEnabled(BakedKeyword)) return WoterShadowMode.Baked;
            if (mat.IsKeywordEnabled(HybridKeyword)) return WoterShadowMode.RealtimeAndBaked;
            if (mat.IsKeywordEnabled(RealtimeKeyword)) return WoterShadowMode.Realtime;
            if (!mat.HasProperty(ShadowModeProp)) return WoterShadowMode.Realtime;
            return (WoterShadowMode)Mathf.Clamp(Mathf.RoundToInt(mat.GetFloat(ShadowModeProp)), 0, 3);
        }

        public static void SetShadowMode(Material mat, WoterShadowMode mode)
        {
            if (mat == null) return;
            Undo.RecordObject(mat, "Set Woter Shadow Mode");
            if (mat.HasProperty(ShadowModeProp)) mat.SetFloat(ShadowModeProp, (float)mode);

            mat.DisableKeyword(OffKeyword);
            mat.DisableKeyword(RealtimeKeyword);
            mat.DisableKeyword(BakedKeyword);
            mat.DisableKeyword(HybridKeyword);

            if (mode == WoterShadowMode.Off) mat.EnableKeyword(OffKeyword);
            else if (mode == WoterShadowMode.Baked) mat.EnableKeyword(BakedKeyword);
            else if (mode == WoterShadowMode.RealtimeAndBaked) mat.EnableKeyword(HybridKeyword);
            else mat.EnableKeyword(RealtimeKeyword);

            EditorUtility.SetDirty(mat);
        }

        public static string DescribeMode(WoterShadowMode mode)
        {
            if (mode == WoterShadowMode.Off)
            {
                return "Shadows Off: Compiles out shadow attenuation (0 texture taps).";
            }

            if (mode == WoterShadowMode.Baked)
            {
                return "Baked Mode (Recommended for Low-End PCs & Quest): 1 single texture tap evaluates 12-ray soft solar penumbra, roof sky occlusion, and Baked Point/Spot lights at 0.00 ms runtime shadow-pass cost.";
            }

            if (mode == WoterShadowMode.RealtimeAndBaked)
            {
                return "Realtime + Baked Hybrid: Combines high-fidelity baked static penumbra & indoor roof occlusion with live dynamic avatar/prop shadows.";
            }

            return "Realtime Mode: Dirty-tracked world-space sun shadow map (0 draw calls when static) attenuates water specular reflections, seabed caustics, and ceiling patterns.";
        }

        public static bool Draw(MaterialEditor editor, MaterialProperty[] props, string shaderTag)
        {
            Material activeMat = editor.target as Material;
            if (activeMat == null) return false;

            string key = WoterAccordionDrawer.BuildStateKey(shaderTag, "shadows_baked");
            bool changed = false;

            WoterAccordionDrawer.DrawCard(key, "Shadows & Baked Lighting", defaultExpanded: true, () =>
            {
                WoterShadowMode current = GetShadowMode(activeMat);
                WoterPropertyTooltips.TryGetExplanation(ShadowModeProp, out string modeTip);
                int nextIdx = EditorGUILayout.Popup(new GUIContent("Shadow & Light Mode", modeTip), (int)current, ModeLabels);
                WoterShadowMode next = (WoterShadowMode)Mathf.Clamp(nextIdx, 0, 3);
                EditorGUILayout.HelpBox(DescribeMode(next), MessageType.Info);

                if (next != current)
                {
                    for (int i = 0; i < editor.targets.Length; i++)
                    {
                        Material m = editor.targets[i] as Material;
                        if (m != null) SetShadowMode(m, next);
                    }

                    changed = true;
                }

                EditorGUI.BeginChangeCheck();
                if (next != WoterShadowMode.Off)
                {
                    DrawProp(editor, props, "_ShadowStrength");
                    DrawProp(editor, props, "_ShadowSpecSuppression");
                }

                if (next == WoterShadowMode.Baked || next == WoterShadowMode.RealtimeAndBaked)
                {
                    DrawProp(editor, props, BakedShadowMapProp);
                    DrawBakeButton(activeMat);
                }

                changed |= EditorGUI.EndChangeCheck();
            });

            return changed;
        }

        private static void DrawBakeButton(Material activeMat)
        {
            EditorGUILayout.Space(2.0f);
            if (!GUILayout.Button("Bake Water Surface Lights & Soft Shadows (256x256 PNG)")) return;

            Material surface = activeMat;
            if (!WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(activeMat))
            {
                Material resolved = WoterCompanionMaterialLocator.ResolveCompanion(activeMat);
                if (resolved != null) surface = resolved;
            }

            WoterRealtimeSunShadowMap rtShadow = Object.FindAnyObjectByType<WoterRealtimeSunShadowMap>();
            Vector3 center = rtShadow != null
                ? rtShadow.transform.position
                : new Vector3(0.0f, WoterDemoScenePopulator.WaterLevelY, 6.0f);
            float size = rtShadow != null ? (rtShadow.DomainHalfExtent * 2.0f) : 32.0f;

            string folder = WoterDemoScenePopulator.ShowcaseMatFolder;
            string outPath = Path.Combine(folder, "WoterBakedWaterShadows.png").Replace('\\', '/');
            WoterWaterShadowBaker.BakeToAssetAndAssign(
                surface, WaterShadowBakeRequest.Default(center, size), outPath);
        }

        private static void DrawProp(MaterialEditor editor, MaterialProperty[] props, string name)
        {
            for (int i = 0; i < props.Length; i++)
            {
                if (props[i] != null && props[i].name == name)
                {
                    editor.ShaderProperty(props[i], WoterPropertyTooltips.GetContent(props[i]));
                    return;
                }
            }
        }
    }
}
