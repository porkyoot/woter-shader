using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Renders accessible, persistent accordion foldout cards with plain-English hover toasts
    /// for all WoterShoder Material Inspectors.
    /// </summary>
    public static class WoterAccordionDrawer
    {
        private static GUIStyle _headerBoxStyle;
        private static GUIStyle _bodyBoxStyle;
        private static GUIStyle _foldoutTitleStyle;

        public static string BuildStateKey(string shaderTag, string sectionId)
        {
            return "WoterShoder.Accordion." + shaderTag + "." + sectionId;
        }

        public static bool GetExpanded(string stateKey, bool defaultExpanded = true)
        {
            return SessionState.GetBool(stateKey, defaultExpanded);
        }

        public static void SetExpanded(string stateKey, bool expanded)
        {
            SessionState.SetBool(stateKey, expanded);
        }

        public static void DrawCard(string stateKey, string title, bool defaultExpanded, Action drawBody)
        {
            GUIContent header = WoterPropertyTooltips.GetSectionContent(stateKey, title);
            if (DrawFoldoutHeader(stateKey, header, defaultExpanded, null) && drawBody != null)
            {
                using (new EditorGUILayout.VerticalScope(_bodyBoxStyle)) drawBody();
            }
        }

        public static bool DrawToggleCard(string stateKey, string title, bool isEnabled, Action drawBody)
        {
            bool nextEnabled = isEnabled;
            GUIContent header = WoterPropertyTooltips.GetSectionContent(stateKey, title);
            bool expanded = DrawFoldoutHeader(stateKey, header, true, () =>
            {
                nextEnabled = EditorGUILayout.Toggle(GUIContent.none, isEnabled, GUILayout.Width(18.0f));
            });

            if (expanded && drawBody != null)
            {
                using (new EditorGUILayout.VerticalScope(_bodyBoxStyle)) drawBody();
            }

            return nextEnabled;
        }

        private static bool DrawFoldoutHeader(string stateKey, GUIContent title, bool defaultOpen, Action drawPrefix)
        {
            if (_headerBoxStyle == null)
            {
                _headerBoxStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(8, 8, 5, 5),
                    margin = new RectOffset(2, 2, 2, 0)
                };
                _bodyBoxStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(12, 8, 6, 8),
                    margin = new RectOffset(2, 2, 0, 4)
                };
                _foldoutTitleStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            }

            bool expanded = GetExpanded(stateKey, defaultOpen);
            EditorGUILayout.Space(3.0f);
            using (new EditorGUILayout.HorizontalScope(_headerBoxStyle))
            {
                if (drawPrefix != null) drawPrefix();
                bool next = EditorGUILayout.Foldout(expanded, title, toggleOnLabelClick: true, _foldoutTitleStyle);
                if (next != expanded) SetExpanded(stateKey, next);
                return next;
            }
        }

        public static bool DrawFeatureSections(
            MaterialEditor editor,
            MaterialProperty[] props,
            string shaderTag,
            IReadOnlyList<WoterFeatureSectionSpec> sections)
        {
            bool anyChanged = false;
            for (int i = 0; i < sections.Count; i++)
            {
                WoterFeatureSectionSpec spec = sections[i];
                string key = BuildStateKey(shaderTag, spec.SectionId);
                bool defaultOpen = spec.SectionId != "pipeline";

                if (!string.IsNullOrEmpty(spec.TogglePropertyName))
                {
                    anyChanged |= DrawOptionalFeatureCard(editor, props, key, spec);
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    DrawCard(key, spec.Title, defaultOpen, () => DrawSectionBody(editor, props, spec));
                    anyChanged |= EditorGUI.EndChangeCheck();
                }
            }

            return anyChanged;
        }

        private static bool DrawOptionalFeatureCard(
            MaterialEditor editor,
            MaterialProperty[] props,
            string stateKey,
            WoterFeatureSectionSpec spec)
        {
            bool currentOn = spec.ReadToggle(editor.target as Material);
            bool bodyChanged = false;
            bool nextOn = DrawToggleCard(stateKey, spec.Title, currentOn, () =>
            {
                using (new EditorGUI.DisabledScope(!currentOn))
                {
                    EditorGUI.BeginChangeCheck();
                    DrawSectionBody(editor, props, spec);
                    bodyChanged = EditorGUI.EndChangeCheck();
                }
            });

            if (nextOn == currentOn) return bodyChanged;
            spec.WriteToggle(editor.targets, nextOn);
            return true;
        }

        private static void DrawSectionBody(MaterialEditor editor, MaterialProperty[] props, WoterFeatureSectionSpec spec)
        {
            for (int p = 0; p < spec.PropertyNames.Count; p++)
            {
                string targetName = spec.PropertyNames[p];
                MaterialProperty found = MaterialEditor.GetMaterialProperty(editor.targets, targetName);
                if (found == null || found.name != targetName) continue;
                editor.ShaderProperty(found, WoterPropertyTooltips.GetContent(found));
                DrawAutoEnvRebakeButton(editor.target as Material, targetName);
            }

            if (!spec.IncludePipelineControls) return;
            EditorGUILayout.Space(2.0f);
            editor.EnableInstancingField();
            editor.RenderQueueField();
        }

        private static void DrawAutoEnvRebakeButton(Material activeMat, string propName)
        {
            if (activeMat == null || propName != WoterEnvironmentColorBaker.AutoEnvColorsProp) return;
            GUIContent btn = new GUIContent(
                "Re-Bake Colors from Scene Environment Now",
                "Samples Skybox, Reflection Probes, Ambient Lighting, and Sun to update water and companion colors.");
            if (GUILayout.Button(btn))
            {
                WoterEnvironmentColorBaker.BakeFromActiveScene(activeMat, recordUndo: true);
            }
        }
    }
}
