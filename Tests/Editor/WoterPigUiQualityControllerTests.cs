using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPigUiQualityControllerTests
    {
        [Test]
        public void QualityControllerSpec_AlignsWithFivePerformanceTiersAnd40FpsTarget()
        {
            AdaptiveFpsConfig cfg = AdaptiveFpsConfig.Default40Fps;
            Assert.AreEqual(40.0f, cfg.TargetMinFps, 1e-4f);
            Assert.Greater(cfg.UpgradeHysteresisFps, cfg.TargetMinFps + 8.0f);
            Assert.AreEqual(WaterQualityTier.High, cfg.MaxAutoTier);
            StringAssert.Contains("WoterPigUiQualityController", WoterPigUiUdonBinder.QualityControllerTypeName);
        }
    }
}
