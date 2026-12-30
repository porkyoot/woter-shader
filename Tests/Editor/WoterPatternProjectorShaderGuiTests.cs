using System.Collections.Generic;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPatternProjectorShaderGuiTests
    {
        [Test]
        public void GetFeatureSections_CoversAllVisibleProjectorPropertiesWithWindAndAnimationToggles()
        {
            IReadOnlyList<WoterFeatureSectionSpec> sections = WoterPatternProjectorShaderGui.GetFeatureSections();
            Assert.AreEqual(6, sections.Count);
            Assert.AreEqual("_EnableWind", sections[2].TogglePropertyName);
            Assert.AreEqual("_EnableAnimation", sections[3].TogglePropertyName);
            Assert.AreEqual("_EnableDynamicWaves", sections[4].TogglePropertyName);
            Assert.IsTrue(WoterPatternProjectorShaderGui.DescribeProjectorMode(WoterProjectorMode.DepthVolume).Contains("1 draw call"));
            Assert.IsTrue(WoterPatternProjectorShaderGui.DescribeProjectorMode(WoterProjectorMode.SurfaceOverlay).Contains("Quest"));

            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.ProjectorShaderName, sections);
        }
    }
}
