using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterQualityUdonControllerTests
    {
        [Test]
        public void CoreUdonQualityController_LivesInPigUiFreeAssemblyAndTargets40Fps()
        {
            AdaptiveFpsConfig cfg = AdaptiveFpsConfig.Default40Fps;
            Assert.AreEqual(40.0f, cfg.TargetMinFps, 1e-4f);
            Assert.Greater(cfg.UpgradeHysteresisFps, cfg.TargetMinFps + 8.0f);
            StringAssert.Contains("Is.Pig.WoterShoder.Udon", WoterPigUiUdonBinder.QualityControllerTypeName);
            StringAssert.DoesNotContain("PigUi", WoterPigUiUdonBinder.QualityControllerTypeName);
        }
    }
}
