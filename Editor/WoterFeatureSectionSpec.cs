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
            string kw = ResolveKeyword();
            if (!string.IsNullOrEmpty(kw))
            {
                return WoterMaterialSyncService.IsKeywordToggleEnabled(mat, TogglePropertyName, kw);
            }

            return mat != null && mat.HasProperty(TogglePropertyName) && mat.GetFloat(TogglePropertyName) >= 0.5f;
        }

        public void WriteToggle(UnityEngine.Object[] targets, bool enabled)
        {
            string kw = ResolveKeyword();
            for (int i = 0; i < targets.Length; i++)
            {
                Material mat = targets[i] as Material;
                if (mat == null) continue;
                if (!string.IsNullOrEmpty(kw))
                {
                    WoterMaterialSyncService.SetKeywordToggleEnabled(mat, TogglePropertyName, kw, enabled);
                }
                else if (mat.HasProperty(TogglePropertyName))
                {
                    Undo.RecordObject(mat, "Toggle " + Title);
                    mat.SetFloat(TogglePropertyName, enabled ? 1.0f : 0.0f);
                    EditorUtility.SetDirty(mat);
                }
            }
        }

        private string ResolveKeyword()
        {
            if (TogglePropertyName == WoterMaterialSyncService.EnableAnimationProp) return WoterMaterialSyncService.AnimationKeyword;
            if (TogglePropertyName == WoterMaterialSyncService.EnableDynamicWavesProp) return WoterMaterialSyncService.DynamicWavesKeyword;
            return string.Empty;
        }
    }
}
