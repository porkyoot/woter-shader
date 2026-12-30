using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Inspector accordion for WoterShoder's three reflection modes:
    /// 1) Reflection Probes (Box-Projected + Blended), 2) VRChat Hybrid (Probes + Avatar Mirror),
    /// and 3) VRChat Full Planar Mirror Alone.
    /// </summary>
    public static class WoterReflectionsAccordionSection
    {
        private static readonly string[] ModeLabels =
        {
            "Reflection Probes (Fastest - 0 Mirror Draw Calls)",
            "VRChat Hybrid: Reflection Probes + Avatar Mirror",
            "VRChat Full Planar Mirror Alone (0 Cubemap Taps)"
        };

        public static string DescribeActiveMode(WoterReflectionMode mode)
        {
            if (mode == WoterReflectionMode.AvatarMirrorAndProbes)
            {
                return "Hybrid Mode: World & sky sample Box-Projected Reflection Probes; VRChat Mirror clears to RGBA(0,0,0,0) and renders only Avatar layers (transparent hair/glasses halo-free).";
            }

            if (mode == WoterReflectionMode.FullMirror)
            {
                return "Full Mirror Mode: Skips all cubemap fetches and reflects World, Transparent FX, and Avatars solely via VRChat's stereo planar mirror (_ReflectionTex0/_ReflectionTex1).";
            }

            return "Probes Mode: Maximum FPS for PC & Quest. Samples Box-Projected Reflection Probes with UNITY_BRANCH probe blending and horizon trough guard.";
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
            int nextIndex = EditorGUILayout.Popup("Reflection Pipeline", (int)current, ModeLabels);
            WoterReflectionMode next = (WoterReflectionMode)Mathf.Clamp(nextIndex, 0, 2);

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

            if (mode != WoterReflectionMode.FullMirror)
            {
                DrawPropIfFound(editor, props, "_EnableBoxProjection");
            }

            if (mode != WoterReflectionMode.Probes)
            {
                DrawPropIfFound(editor, props, "_MirrorDistortion");
            }

            DrawPropIfFound(editor, props, "_HorizonSkyColor");
            DrawPropIfFound(editor, props, "_ZenithSkyColor");
            DrawPropIfFound(editor, props, "_MinAmbientFloor");
        }

        private static void DrawSceneRigSetupAction(Material activeMat)
        {
            WoterReflectionMode mode = WoterVrcMirrorConfigurator.GetReflectionMode(activeMat);
            bool hasVrcSdk = WoterVrcMirrorConfigurator.ResolveVrcMirrorComponentType() != null;

            string btnLabel = "Align Scene Water Quad & Probe (Install VRCSDK3 for Live Mirror)";
            if (mode == WoterReflectionMode.Probes)
            {
                btnLabel = "Configure Scene Reflection Probe for Water";
            }
            else if (hasVrcSdk)
            {
                btnLabel = "Configure Scene Water & VRChat Mirror for Active Mode";
            }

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
                    editor.ShaderProperty(props[i], props[i].displayName);
                    return;
                }
            }
        }
    }
}
