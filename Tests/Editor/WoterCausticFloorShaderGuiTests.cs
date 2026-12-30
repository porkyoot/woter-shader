using System.Collections.Generic;
using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterCausticFloorShaderGuiTests
    {
        [Test]
        public void GetFeatureSections_CoversAllVisibleCausticFloorPropertiesWithOptionalAnimationAccordion()
        {
            IReadOnlyList<WoterFeatureSectionSpec> sections = WoterCausticFloorShaderGui.GetFeatureSections();
            Assert.AreEqual(7, sections.Count);
            Assert.AreEqual("shadows_baked", sections[2].SectionId);
            Assert.AreEqual("_EnableWind", sections[3].TogglePropertyName);
            Assert.AreEqual("_EnableAnimation", sections[4].TogglePropertyName);
            Assert.AreEqual("_EnableDynamicWaves", sections[5].TogglePropertyName);
            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.CausticFloorShaderName, sections);
        }
    }
}
