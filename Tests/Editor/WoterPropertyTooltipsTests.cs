using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPropertyTooltipsTests
    {
        [Test]
        public void EveryVisiblePropertyAcrossAllThreeShaders_HasFriendlyLabelAndDetailedHoverExplanation()
        {
            string[] shaderNames =
            {
                WoterCompanionMaterialLocator.SurfaceShaderName,
                WoterCompanionMaterialLocator.CausticFloorShaderName,
                WoterCompanionMaterialLocator.ProjectorShaderName
            };

            for (int s = 0; s < shaderNames.Length; s++)
            {
                Shader shader = Shader.Find(shaderNames[s]);
                Assert.IsNotNull(shader, $"Expected shader '{shaderNames[s]}' to exist.");

                int propCount = ShaderUtil.GetPropertyCount(shader);
                for (int p = 0; p < propCount; p++)
                {
                    if (ShaderUtil.IsShaderPropertyHidden(shader, p)) continue;

                    string propName = ShaderUtil.GetPropertyName(shader, p);
                    string displayLabel = ShaderUtil.GetPropertyDescription(shader, p);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(displayLabel),
                        $"Property '{propName}' on '{shaderNames[s]}' must have a friendly display label.");

                    bool hasTip = WoterPropertyTooltips.TryGetExplanation(propName, out string explanation);
                    Assert.IsTrue(hasTip, $"Missing hover toast explanation for '{propName}' on '{shaderNames[s]}'.");
                    Assert.GreaterOrEqual(explanation.Length, 35,
                        $"Hover explanation for '{propName}' should provide a clear, helpful description.");
                }
            }

            GUIContent sectionContent = WoterPropertyTooltips.GetSectionContent("dielectric_optics", "Liquid Physics & Sun Sparkles");
            StringAssert.Contains("Liquid Physics", sectionContent.text);
            Assert.Greater(sectionContent.tooltip.Length, 25);
        }
    }
}
