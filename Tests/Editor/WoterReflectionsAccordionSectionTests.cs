using NUnit.Framework;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterReflectionsAccordionSectionTests
    {
        [Test]
        public void DescribeActiveMode_ReturnsDistinctPerformanceGuidanceForAllThreeReflectionModes()
        {
            string probesDesc = WoterReflectionsAccordionSection.DescribeActiveMode(WoterReflectionMode.Probes);
            string hybridDesc = WoterReflectionsAccordionSection.DescribeActiveMode(WoterReflectionMode.AvatarMirrorAndProbes);
            string fullDesc = WoterReflectionsAccordionSection.DescribeActiveMode(WoterReflectionMode.FullMirror);

            Assert.IsTrue(probesDesc.Contains("Box-Projected"));
            Assert.IsTrue(hybridDesc.Contains("RGBA(0,0,0,0)"));
            Assert.IsTrue(fullDesc.Contains("_ReflectionTex0"));
        }
    }
}
