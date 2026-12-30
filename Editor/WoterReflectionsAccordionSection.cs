using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Inspector accordion for WoterShoder's two reflection modes:
    /// 1) Reflection Probes (Box-Projected + Skybox fallback, fastest), and
    /// 2) VRChat Full Planar Mirror Alone (exact world + avatar reflection, 0 cubemap taps).
    /// </summary>
    public static class WoterReflectionsAccordionSection
    {
        private static readonly string[] ModeLabels =
        {
            "Reflection Probes (Fastest - 0 Mirror Draw Calls)",
            "VRChat Full Planar Mirror Alone (0 Cubemap Taps)"
        };

        public static string DescribeActiveMode(WoterReflectionMode mode)
        {
            if (mode == WoterReflectionMode.FullMirror)
            {
                return "Full Mirror Mode: Skips all cubemap fetches and reflects World, Transparent FX, and Avatars 1:1 via VRChat's stereo planar mirror (_ReflectionTex0/_ReflectionTex1).";
            }

            return "Probes Mode: Maximum FPS for low-end PC & Quest. Samples Box-Projected Reflection Probes inside their room bounds and blends cleanly to the skybox outside.";
        }

        public static bool Draw(MaterialEditor editor, MaterialProperty[] props, string shaderTag)
        {
            Material activeMat = editor.target as Material;
            if (activeMat == null) return false;

            string key = WoterAccordionDrawer.BuildStateKey(shaderTag, "reflections");
            bool changed = false;

            WoterAccordionDrawer.DrawCard(key, "Reflections (Probes & VRChat Mirror)", defaultExpanded: true, () =>
            {
                changed |= DrawModeSelector(editor, activeMat);
                EditorGUI.BeginChangeCheck();
                DrawContextualProperties(editor, props, WoterVrcMirrorConfigurator.GetReflectionMode(activeMat));
                changed |= EditorGUI.EndChangeCheck();
                DrawSceneRigSetupAction(activeMat);
            });

            return changed;
        }

        private static bool DrawModeSelector(MaterialEditor editor, Material activeMat)
        {
            WoterReflectionMode current = WoterVrcMirrorConfigurator.GetReflectionMode(activeMat);
            WoterPropertyTooltips.TryGetExplanation("_ReflectionMode", out string modeTip);
            GUIContent popupLabel = new GUIContent("Reflection Quality Mode", modeTip);
            int nextIndex = EditorGUILayout.Popup(popupLabel, (int)current, ModeLabels);
            WoterReflectionMode next = (WoterReflectionMode)Mathf.Clamp(nextIndex, 0, 1);

            EditorGUILayout.HelpBox(DescribeActiveMode(next), MessageType.Info);
            if (next == current) return false;

            for (int i = 0; i < editor.targets.Length; i++)
            {
                Material mat = editor.targets[i] as Material;
                if (mat != null) WoterVrcMirrorConfigurator.ConfigureSceneWaterForMaterial(mat, next);
            }

            return true;
        }

        private static void DrawContextualProperties(
            MaterialEditor editor,
            MaterialProperty[] props,
            WoterReflectionMode mode)
        {
            DrawPropIfFound(editor, props, "_ReflectionIntensity");
            if (mode == WoterReflectionMode.Probes) DrawPropIfFound(editor, props, "_EnableBoxProjection");
            else DrawPropIfFound(editor, props, "_MirrorDistortion");
            DrawPropIfFound(editor, props, "_HorizonSkyColor");
            DrawPropIfFound(editor, props, "_ZenithSkyColor");
            DrawPropIfFound(editor, props, "_MinAmbientFloor");
        }

        private static void DrawSceneRigSetupAction(Material activeMat)
        {
            WoterReflectionMode mode = WoterVrcMirrorConfigurator.GetReflectionMode(activeMat);
            bool hasVrcSdk = WoterVrcMirrorConfigurator.ResolveVrcMirrorComponentType() != null;

            string btnLabel = "Align Scene Water Quad & Probe (Install VRCSDK3 for Live Mirror)";
            if (mode == WoterReflectionMode.Probes) btnLabel = "Configure Scene Reflection Probe for Water";
            else if (hasVrcSdk) btnLabel = "Configure Scene Water & VRChat Mirror for Full Mirror Mode";

            EditorGUILayout.Space(2.0f);
            if (GUILayout.Button(btnLabel))
            {
                int count = WoterVrcMirrorConfigurator.ConfigureSceneWaterForMaterial(activeMat, mode);
                Debug.Log($"[WoterShoder] Configured {count} scene water object(s) for {mode} reflection mode.");
            }
        }

        private static void DrawPropIfFound(MaterialEditor editor, MaterialProperty[] props, string name)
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
