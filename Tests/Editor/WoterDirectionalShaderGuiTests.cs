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
            Assert.AreEqual(7, sections.Count);
            Assert.AreEqual("_EnableWind", sections[2].TogglePropertyName);
            Assert.AreEqual("reflections", sections[3].SectionId);
            Assert.AreEqual("_EnableAnimation", sections[4].TogglePropertyName);
            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.SurfaceShaderName, sections);
        }
    }
}
