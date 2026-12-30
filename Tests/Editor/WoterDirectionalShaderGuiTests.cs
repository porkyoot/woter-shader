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
            Assert.AreEqual(5, sections.Count);
            Assert.AreEqual("_EnableAnimation", sections[2].TogglePropertyName);
            WoterAccordionDrawerTests.AssertShaderAccordionBijection(
                WoterCompanionMaterialLocator.SurfaceShaderName, sections);
        }
    }
}
