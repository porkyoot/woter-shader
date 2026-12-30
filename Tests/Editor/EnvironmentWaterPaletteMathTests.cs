using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class EnvironmentWaterPaletteMathTests
    {
        [Test]
        public void DaylightVsSunsetVsNight_ProducesHarmonizedPhysicallyGroundedWaterPalettes()
        {
            BakedWaterColorPalette day = EnvironmentWaterPaletteMath.ComputePalette(
                EnvironmentColorSample.DefaultDaylight, 0.22f, 0.88f);

            Assert.AreEqual(0.22f, day.ShallowDownColor.a, 1e-4f);
            Assert.AreEqual(0.88f, day.DeepOutColor.a, 1e-4f);
            Assert.Greater(day.ShallowDownColor.b, day.ShallowDownColor.r * 3.0f,
                "Daylight shallow water must selectively absorb red and transmit cyan-blue.");
            Assert.Greater(day.HorizonSkyColor.b, day.ZenithSkyColor.r);

            BakedWaterColorPalette sunset = EnvironmentWaterPaletteMath.ComputePalette(new EnvironmentColorSample
            {
                SkyHorizon = new Color(0.96f, 0.48f, 0.22f, 1.0f),
                SkyZenith = new Color(0.26f, 0.22f, 0.46f, 1.0f),
                SunColor = new Color(1.00f, 0.56f, 0.24f, 1.0f),
                SunElevation01 = 0.25f
            });

            Assert.Greater(sunset.HorizonSkyColor.r, day.HorizonSkyColor.r,
                "Golden sunset environment must bake warm horizon reflection fallback.");
            float sunsetCrestWarmth = sunset.WavePeakGlowColor.r / Mathf.Max(sunset.WavePeakGlowColor.b, 1e-4f);
            float dayCrestWarmth = day.WavePeakGlowColor.r / Mathf.Max(day.WavePeakGlowColor.b, 1e-4f);
            Assert.Greater(sunsetCrestWarmth, dayCrestWarmth,
                "Sunset sunlight should warm up wave-peak subsurface glow relative to midday.");

            BakedWaterColorPalette night = EnvironmentWaterPaletteMath.ComputePalette(new EnvironmentColorSample
            {
                SkyHorizon = new Color(0.03f, 0.05f, 0.10f, 1.0f),
                SkyZenith = new Color(0.01f, 0.02f, 0.05f, 1.0f),
                SunColor = new Color(0.15f, 0.20f, 0.30f, 1.0f),
                SunElevation01 = 0.02f
            });

            Assert.Less(
                EnvironmentWaterPaletteMath.ComputeLuminance(night.DeepOutColor),
                EnvironmentWaterPaletteMath.ComputeLuminance(day.DeepOutColor) * 0.55f,
                "Night skybox must automatically darken baked deep water volume color.");
        }
    }
}
