using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterReflectionsAccordionSectionTests
    {
        [Test]
        public void DescribeActiveMode_ReturnsDistinctPerformanceGuidanceForProbesAndFullMirrorModes()
        {
            string probesDesc = WoterReflectionsAccordionSection.DescribeActiveMode(WoterReflectionMode.Probes);
            string fullDesc = WoterReflectionsAccordionSection.DescribeActiveMode(WoterReflectionMode.FullMirror);

            Assert.IsTrue(probesDesc.Contains("Box-Projected"));
            Assert.IsTrue(fullDesc.Contains("_ReflectionTex0"));
        }
    }
}
