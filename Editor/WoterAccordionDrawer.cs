using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Immutable descriptor for a single-responsibility feature accordion section in a Woter ShaderGUI.
    /// </summary>
    public sealed class WoterFeatureSectionSpec
    {
        public string SectionId { get; }
        public string Title { get; }
        public string TogglePropertyName { get; }
        public IReadOnlyList<string> PropertyNames { get; }
        public bool IncludePipelineControls { get; }

        private WoterFeatureSectionSpec(string sectionId, string title, string toggleProp, string[] props)
        {
            SectionId = sectionId;
            Title = title;
            TogglePropertyName = toggleProp ?? string.Empty;
            PropertyNames = props ?? Array.Empty<string>();
            IncludePipelineControls = sectionId == "pipeline";
        }

        public static WoterFeatureSectionSpec Standard(string sectionId, string title, params string[] propertyNames)
        {
            return new WoterFeatureSectionSpec(sectionId, title, string.Empty, propertyNames);
        }

        public static WoterFeatureSectionSpec OptionalToggle(
            string sectionId,
            string title,
            string togglePropertyName,
            params string[] propertyNames)
        {
            return new WoterFeatureSectionSpec(sectionId, title, togglePropertyName, propertyNames);
        }

        public static WoterFeatureSectionSpec Pipeline(string title, params string[] propertyNames)
        {
            return new WoterFeatureSectionSpec("pipeline", title, string.Empty, propertyNames);
        }

        public static HashSet<string> CollectMappedPropertyNames(IReadOnlyList<WoterFeatureSectionSpec> sections)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < sections.Count; i++)
            {
                WoterFeatureSectionSpec spec = sections[i];
                if (!string.IsNullOrEmpty(spec.TogglePropertyName)) names.Add(spec.TogglePropertyName);
                for (int p = 0; p < spec.PropertyNames.Count; p++) names.Add(spec.PropertyNames[p]);
            }

            return names;
        }

        public bool ReadToggle(Material mat)
        {
            if (TogglePropertyName == WoterMaterialSyncService.EnableAnimationProp)
            {
                return WoterMaterialSyncService.IsAnimationEnabled(mat);
            }

            return mat != null && mat.HasProperty(TogglePropertyName) && mat.GetFloat(TogglePropertyName) >= 0.5f;
        }

        public void WriteToggle(UnityEngine.Object[] targets, bool enabled)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                Material mat = targets[i] as Material;
                if (mat == null) continue;
                if (TogglePropertyName == WoterMaterialSyncService.EnableAnimationProp)
                {
                    WoterMaterialSyncService.SetAnimationEnabled(mat, enabled);
                }
                else if (mat.HasProperty(TogglePropertyName))
                {
                    Undo.RecordObject(mat, "Toggle " + Title);
                    mat.SetFloat(TogglePropertyName, enabled ? 1.0f : 0.0f);
                    EditorUtility.SetDirty(mat);
                }
            }
        }
    }

    /// <summary>
    /// Renders accessible, persistent accordion foldout cards for WoterShoder Material Inspectors.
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
            if (DrawFoldoutHeader(stateKey, title, defaultExpanded, null) && drawBody != null)
            {
                using (new EditorGUILayout.VerticalScope(_bodyBoxStyle)) drawBody();
            }
        }

        public static bool DrawToggleCard(string stateKey, string title, bool isEnabled, Action drawBody)
        {
            bool nextEnabled = isEnabled;
            bool expanded = DrawFoldoutHeader(stateKey, title, true, () =>
            {
                nextEnabled = EditorGUILayout.Toggle(GUIContent.none, isEnabled, GUILayout.Width(18.0f));
            });

            if (expanded && drawBody != null)
            {
                using (new EditorGUILayout.VerticalScope(_bodyBoxStyle)) drawBody();
            }

            return nextEnabled;
        }

        private static bool DrawFoldoutHeader(string stateKey, string title, bool defaultOpen, Action drawPrefix)
        {
            EnsureStyles();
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
                for (int i = 0; i < props.Length; i++)
                {
                    if (props[i] != null && props[i].name == targetName)
                    {
                        editor.ShaderProperty(props[i], props[i].displayName);
                        break;
                    }
                }
            }

            if (!spec.IncludePipelineControls) return;
            EditorGUILayout.Space(2.0f);
            editor.EnableInstancingField();
            editor.RenderQueueField();
        }

        private static void EnsureStyles()
        {
            if (_headerBoxStyle != null) return;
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
            _foldoutTitleStyle = new GUIStyle(EditorStyles.foldout)
            {
                fontStyle = FontStyle.Bold
            };
        }
    }
}
