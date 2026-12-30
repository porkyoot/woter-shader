using System.Collections.Generic;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDirectionalShaderGuiTests
    {
        [Test]
        public void GetFeatureSections_CoversAllVisibleSurfacePropertiesWithOptionalAnimationAccordion()
        {
            IReadOnlyList<WoterFeatureSectionSpec> sections = WoterDirectionalShaderGui.GetFeatureSections();
            Assert.AreEqual(9, sections.Count);
            Assert.AreEqual("_EnableWind", sections[2].TogglePropertyName);
            Assert.AreEqual("reflections", sections[3].SectionId);
            Assert.AreEqual("shadows_baked", sections[4].SectionId);
            Assert.AreEqual("_EnableAnimation", sections[5].TogglePropertyName);
            Assert.AreEqual("_EnableDynamicWaves", sections[6].TogglePropertyName);
            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.SurfaceShaderName, sections);
        }
    }
}
