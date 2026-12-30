using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Sampled environment illumination from the active scene's Skybox, Reflection Probes,
    /// Ambient Spherical Harmonics, and Directional Sun.
    /// </summary>
    public struct EnvironmentColorSample
    {
        public Color SkyHorizon;
        public Color SkyZenith;
        public Color SunColor;
        public float SunElevation01;

        public static EnvironmentColorSample DefaultDaylight => new EnvironmentColorSample
        {
            SkyHorizon = new Color(0.50f, 0.73f, 0.94f, 1.0f),
            SkyZenith = new Color(0.18f, 0.42f, 0.74f, 1.0f),
            SunColor = new Color(1.00f, 0.96f, 0.88f, 1.0f),
            SunElevation01 = 0.82f
        };
    }

    /// <summary>
    /// Harmonized water surface, sky fallback, underwater absorption/fog, and indoor wall-bounce
    /// palette synthesized from an EnvironmentColorSample.
    /// </summary>
    public struct BakedWaterColorPalette
    {
        public Color HorizonSkyColor;
        public Color ZenithSkyColor;
        public Color ShallowDownColor;
        public Color DeepOutColor;
        public Color WavePeakGlowColor;
        public Color UnderwaterFilterTint;
        public Color UnderwaterDeepFogColor;
        public Color ProjectedBounceTint;
    }

    /// <summary>
    /// Pure deterministic physical water-palette synthesizer coupling real-world water molecular
    /// selective transmittance (cyan-blue passband, red absorption) with scene sky/probe/sun colors.
    /// </summary>
    public static class EnvironmentWaterPaletteMath
    {
        private static readonly Color IntrinsicShallowPass = new Color(0.09f, 0.62f, 0.78f, 1.0f);
        private static readonly Color IntrinsicDeepPass = new Color(0.16f, 0.56f, 0.88f, 1.0f);
        private static readonly Color IntrinsicCrestPass = new Color(0.16f, 0.82f, 0.92f, 1.0f);

        public static BakedWaterColorPalette ComputePalette(
            EnvironmentColorSample sample,
            float shallowAlpha = 0.20f,
            float deepAlpha = 0.90f)
        {
            Color hor = ClampHdrFloor(sample.SkyHorizon, 0.03f, 1.40f);
            Color zen = ClampHdrFloor(sample.SkyZenith, 0.02f, 1.25f);
            Color sun = ClampHdrFloor(sample.SunColor, 0.08f, 1.50f);
            float elev = Mathf.Clamp01(sample.SunElevation01);

            Color avgSky = Color.Lerp(zen, hor, 0.55f);
            float skyLum = ComputeLuminance(avgSky);
            float lightEnergy = Mathf.Clamp(Mathf.Lerp(0.28f, 1.08f, elev) * Mathf.Lerp(0.55f, 1.15f, skyLum), 0.16f, 1.25f);

            Color normSky = NormalizeChroma(avgSky, 0.85f);
            Color normSun = NormalizeChroma(Color.Lerp(avgSky, sun, 0.65f), 0.95f);

            Color shallowRgb = ModulateAndClamp(IntrinsicShallowPass, Color.Lerp(Color.white, normSky, 0.58f), 0.56f * lightEnergy);
            Color deepRgb = ModulateAndClamp(IntrinsicDeepPass, Color.Lerp(Color.white, normSky, 0.70f), 0.64f * lightEnergy);
            Color crestRgb = ModulateAndClamp(IntrinsicCrestPass, Color.Lerp(Color.white, normSun, 0.62f), 0.68f * Mathf.Max(lightEnergy, 0.35f));

            Color absorbRgb = ModulateAndClamp(new Color(0.32f, 0.82f, 0.95f, 1.0f), Color.Lerp(Color.white, normSky, 0.48f), Mathf.Clamp(0.84f * lightEnergy + 0.12f, 0.25f, 0.98f));
            Color fogRgb = ModulateAndClamp(new Color(0.08f, 0.42f, 0.64f, 1.0f), Color.Lerp(Color.white, normSky, 0.65f), 0.60f * lightEnergy);
            Color bounceRgb = ModulateAndClamp(new Color(0.62f, 0.92f, 1.00f, 1.0f), Color.Lerp(Color.white, normSun, 0.55f), Mathf.Clamp(0.85f * lightEnergy + 0.20f, 0.35f, 1.15f));

            return new BakedWaterColorPalette
            {
                HorizonSkyColor = WithAlpha(hor, 1.0f),
                ZenithSkyColor = WithAlpha(zen, 1.0f),
                ShallowDownColor = WithAlpha(shallowRgb, Mathf.Clamp01(shallowAlpha)),
                DeepOutColor = WithAlpha(deepRgb, Mathf.Clamp01(deepAlpha)),
                WavePeakGlowColor = WithAlpha(crestRgb, 1.0f),
                UnderwaterFilterTint = WithAlpha(absorbRgb, 1.0f),
                UnderwaterDeepFogColor = WithAlpha(fogRgb, 1.0f),
                ProjectedBounceTint = WithAlpha(bounceRgb, 1.0f)
            };
        }

        public static float ComputeLuminance(Color c)
        {
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        }

        private static Color NormalizeChroma(Color c, float targetPeak)
        {
            float peak = Mathf.Max(Mathf.Max(c.r, c.g), Mathf.Max(c.b, 0.05f));
            float s = targetPeak / peak;
            return new Color(c.r * s, c.g * s, c.b * s, 1.0f);
        }

        private static Color ModulateAndClamp(Color intrinsic, Color envChroma, float gain)
        {
            return new Color(
                Mathf.Clamp(intrinsic.r * envChroma.r * gain, 0.01f, 1.20f),
                Mathf.Clamp(intrinsic.g * envChroma.g * gain, 0.02f, 1.20f),
                Mathf.Clamp(intrinsic.b * envChroma.b * gain, 0.03f, 1.20f),
                1.0f);
        }

        private static Color ClampHdrFloor(Color c, float minVal, float maxVal)
        {
            return new Color(
                Mathf.Clamp(c.r, minVal, maxVal),
                Mathf.Clamp(c.g, minVal, maxVal),
                Mathf.Clamp(c.b, minVal, maxVal),
                1.0f);
        }

        private static Color WithAlpha(Color rgb, float alpha)
        {
            return new Color(rgb.r, rgb.g, rgb.b, alpha);
        }
    }
}
