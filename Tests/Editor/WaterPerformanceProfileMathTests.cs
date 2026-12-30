using NUnit.Framework;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WaterPerformanceProfileMathTests
    {
        [Test]
        public void SliderMappingAndPresets_ProgressMonotonicallyFromPotatoToUltraMirror()
        {
            Assert.AreEqual(WaterQualityTier.Potato, WaterPerformanceProfileMath.SliderToTier(0.0f));
            Assert.AreEqual(WaterQualityTier.Medium, WaterPerformanceProfileMath.SliderToTier(0.5f));
            Assert.AreEqual(WaterQualityTier.High, WaterPerformanceProfileMath.SliderToTier(0.75f));
            Assert.AreEqual(WaterQualityTier.UltraMirror, WaterPerformanceProfileMath.SliderToTier(1.0f));
            Assert.AreEqual(0.75f, WaterPerformanceProfileMath.TierToSlider(WaterQualityTier.High), 1e-4f);

            WaterQualitySettings potato = WaterPerformanceProfileMath.BuildPreset(WaterQualityTier.Potato);
            WaterQualitySettings high = WaterPerformanceProfileMath.BuildPreset(WaterQualityTier.High);
            WaterQualitySettings ultra = WaterPerformanceProfileMath.BuildPreset(WaterQualityTier.UltraMirror);

            Assert.IsFalse(potato.WaveAnimation);
            Assert.IsFalse(potato.DynamicWaves);
            Assert.IsFalse(potato.WallProjectorEnabled);
            Assert.IsTrue(high.WaveAnimation);
            Assert.IsTrue(high.DynamicWaves);
            Assert.IsTrue(high.ShadowsEnabled);
            Assert.IsFalse(high.FullMirrorEnabled);
            Assert.IsTrue(ultra.FullMirrorEnabled);
            Assert.AreEqual("CUSTOM", WaterPerformanceProfileMath.GetProfileLabel(WaterQualityTier.High, isCustom: true));
        }

        [Test]
        public void AdaptiveFpsScaler_DropsBelow40FpsIgnoresSingleSpikesAndRecoversAbove52Fps()
        {
            AdaptiveFpsConfig cfg = AdaptiveFpsConfig.Default40Fps;
            AdaptiveFpsState state = AdaptiveFpsState.Create(WaterQualityTier.High, autoEnabled: true);

            // Warmup at 60 FPS for 3.5s -> must stay on High.
            for (int i = 0; i < 210; i++)
            {
                Assert.IsFalse(WaterPerformanceProfileMath.StepAdaptiveFps(ref state, 1.0f / 60.0f, cfg));
            }

            // Single 15 FPS loading hitch must NOT drop quality tier.
            Assert.IsFalse(WaterPerformanceProfileMath.StepAdaptiveFps(ref state, 1.0f / 15.0f, cfg));
            Assert.AreEqual(WaterQualityTier.High, state.ActiveTier);

            // Sustained 28 FPS (< 40 FPS target) for 4 seconds must downgrade from High -> Medium.
            bool downgraded = false;
            for (int i = 0; i < 120; i++)
            {
                downgraded |= WaterPerformanceProfileMath.StepAdaptiveFps(ref state, 1.0f / 28.0f, cfg);
            }

            Assert.IsTrue(downgraded, "Sustained <40 FPS must downgrade active water tier.");
            Assert.AreEqual(WaterQualityTier.Medium, state.ActiveTier);

            // Sustained 72 FPS (> 52 FPS hysteresis) for 9 seconds must recover Medium -> High (capped at MaxAutoTier).
            bool upgraded = false;
            for (int i = 0; i < 650; i++)
            {
                upgraded |= WaterPerformanceProfileMath.StepAdaptiveFps(ref state, 1.0f / 72.0f, cfg);
            }

            Assert.IsTrue(upgraded, "Sustained >52 FPS should promote tier back toward High.");
            Assert.AreEqual(WaterQualityTier.High, state.ActiveTier);
        }
    }
}
