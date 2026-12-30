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
            Assert.AreEqual(7, sections.Count);
            Assert.AreEqual("shadows_baked", sections[2].SectionId);
            Assert.AreEqual("_EnableWind", sections[3].TogglePropertyName);
            Assert.AreEqual("_EnableAnimation", sections[4].TogglePropertyName);
            Assert.AreEqual("_EnableDynamicWaves", sections[5].TogglePropertyName);
            Assert.IsTrue(WoterPatternProjectorShaderGui.DescribeProjectorMode(WoterProjectorMode.DepthVolume).Contains("1 draw call"));
            Assert.IsTrue(WoterPatternProjectorShaderGui.DescribeProjectorMode(WoterProjectorMode.SurfaceOverlay).Contains("Quest"));

            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.ProjectorShaderName, sections);
        }
    }
}
