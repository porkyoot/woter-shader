using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterAccordionDrawerTests
    {
        [Test]
        public void FoldoutStateAndSectionSpecs_PersistSessionKeysAndMapPropertiesCleanly()
        {
            string key = WoterAccordionDrawer.BuildStateKey("UnitTestShader", "wave_anim");
            WoterAccordionDrawer.SetExpanded(key, false);
            Assert.IsFalse(WoterAccordionDrawer.GetExpanded(key, defaultExpanded: true));

            WoterAccordionDrawer.SetExpanded(key, true);
            Assert.IsTrue(WoterAccordionDrawer.GetExpanded(key, defaultExpanded: false));

            WoterFeatureSectionSpec toggleSpec = WoterFeatureSectionSpec.OptionalToggle(
                "anim", "Wave Animation", "_EnableAnimation", "_WaveSpeed");
            WoterFeatureSectionSpec pipeSpec = WoterFeatureSectionSpec.Pipeline("Pipeline", "_Cull");

            Assert.IsFalse(toggleSpec.IncludePipelineControls);
            Assert.IsTrue(pipeSpec.IncludePipelineControls);

            HashSet<string> mapped = WoterFeatureSectionSpec.CollectMappedPropertyNames(new[] { toggleSpec, pipeSpec });
            Assert.AreEqual(3, mapped.Count);
            Assert.IsTrue(mapped.Contains("_EnableAnimation"));
            Assert.IsTrue(mapped.Contains("_WaveSpeed"));
            Assert.IsTrue(mapped.Contains("_Cull"));
        }

        public static void AssertShaderAccordionBijection(
            string shaderName,
            IReadOnlyList<WoterFeatureSectionSpec> sections)
        {
            Shader shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader, $"Shader '{shaderName}' must compile and load.");

            int totalSlots = 0;
            for (int i = 0; i < sections.Count; i++)
            {
                totalSlots += sections[i].PropertyNames.Count;
                if (!string.IsNullOrEmpty(sections[i].TogglePropertyName)) totalSlots++;
            }

            HashSet<string> mapped = WoterFeatureSectionSpec.CollectMappedPropertyNames(sections);
            Assert.AreEqual(totalSlots, mapped.Count, "Each shader property must belong to at most one SRP accordion section.");

            int count = ShaderUtil.GetPropertyCount(shader);
            for (int p = 0; p < count; p++)
            {
                if (ShaderUtil.IsShaderPropertyHidden(shader, p)) continue;
                string propName = ShaderUtil.GetPropertyName(shader, p);
                Assert.IsTrue(mapped.Contains(propName),
                    $"Visible shader property '{propName}' on '{shaderName}' is missing from SRP accordion sections.");
            }
        }
    }
}
