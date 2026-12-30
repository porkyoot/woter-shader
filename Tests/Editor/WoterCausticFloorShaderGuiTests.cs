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
            Assert.AreEqual(6, sections.Count);
            Assert.AreEqual("_EnableWind", sections[2].TogglePropertyName);
            Assert.AreEqual("_EnableAnimation", sections[3].TogglePropertyName);
            Assert.AreEqual("_EnableDynamicWaves", sections[4].TogglePropertyName);
            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.CausticFloorShaderName, sections);
        }
    }
}
