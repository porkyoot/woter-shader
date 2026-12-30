using System;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    public enum WaterQualityTier
    {
        Potato = 0,
        Low = 1,
        Medium = 2,
        High = 3,
        UltraMirror = 4
    }

    [Serializable]
    public struct WaterQualitySettings
    {
        public WaterQualityTier Tier;
        public bool IsCustom;
        public bool WaveAnimation;
        public bool DynamicWaves;
        public bool ShadowsEnabled;
        public bool WallProjectorEnabled;
        public bool FullMirrorEnabled;
        public float WaveSpeed;
        public float RippleStrength;
        public float ReflectionIntensity;
        public float ShadowStrength;
        public float DynamicWaveStrength;
        public float WaterIor;
        public float Viscosity;
    }

    [Serializable]
    public struct AdaptiveFpsConfig
    {
        public float TargetMinFps;
        public float UpgradeHysteresisFps;
        public float WarmupSeconds;
        public float DowngradeHoldSeconds;
        public float UpgradeHoldSeconds;
        public WaterQualityTier MaxAutoTier;

        public static AdaptiveFpsConfig Default40Fps => new AdaptiveFpsConfig
        {
            TargetMinFps = 40.0f,
            UpgradeHysteresisFps = 52.0f,
            WarmupSeconds = 3.0f,
            DowngradeHoldSeconds = 2.5f,
            UpgradeHoldSeconds = 8.0f,
            MaxAutoTier = WaterQualityTier.High
        };
    }

    public struct AdaptiveFpsState
    {
        public float ElapsedSeconds;
        public float SmoothedFps;
        public float LowFpsHoldSeconds;
        public float HighFpsHoldSeconds;
        public WaterQualityTier ActiveTier;
        public bool AutoEnabled;

        public static AdaptiveFpsState Create(WaterQualityTier initialTier, bool autoEnabled = true)
        {
            return new AdaptiveFpsState
            {
                ElapsedSeconds = 0.0f,
                SmoothedFps = 60.0f,
                LowFpsHoldSeconds = 0.0f,
                HighFpsHoldSeconds = 0.0f,
                ActiveTier = initialTier,
                AutoEnabled = autoEnabled
            };
        }
    }

    /// <summary>
    /// Pure deterministic performance profile presets (5-step performance slider + fine custom overrides)
    /// and 40 FPS target dynamic auto-scaler with hysteresis to prevent quality oscillation.
    /// </summary>
    public static class WaterPerformanceProfileMath
    {
        public const int TierCount = 5;

        public static WaterQualityTier SliderToTier(float normalizedSlider)
        {
            int idx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(normalizedSlider) * (TierCount - 1)), 0, TierCount - 1);
            return (WaterQualityTier)idx;
        }

        public static float TierToSlider(WaterQualityTier tier)
        {
            return Mathf.Clamp01((int)tier / (float)(TierCount - 1));
        }

        public static string GetProfileLabel(WaterQualityTier tier, bool isCustom)
        {
            if (isCustom) return "CUSTOM";
            if (tier == WaterQualityTier.Potato) return "POTATO";
            if (tier == WaterQualityTier.Low) return "LOW";
            if (tier == WaterQualityTier.Medium) return "MEDIUM";
            if (tier == WaterQualityTier.UltraMirror) return "ULTRA";
            return "HIGH";
        }

        public static WaterQualitySettings BuildPreset(WaterQualityTier tier)
        {
            int idx = (int)tier;
            bool anim = idx >= (int)WaterQualityTier.Low;
            bool shadows = idx >= (int)WaterQualityTier.Medium;
            bool projector = idx >= (int)WaterQualityTier.Medium;
            bool dynamic = idx >= (int)WaterQualityTier.High;
            bool mirror = tier == WaterQualityTier.UltraMirror;

            float reflInt = 1.00f;
            if (idx == 0) reflInt = 0.55f;
            else if (idx == 1) reflInt = 0.85f;

            return new WaterQualitySettings
            {
                Tier = tier,
                IsCustom = false,
                WaveAnimation = anim,
                DynamicWaves = dynamic,
                ShadowsEnabled = shadows,
                WallProjectorEnabled = projector,
                FullMirrorEnabled = mirror,
                WaveSpeed = anim ? 1.00f : 0.00f,
                RippleStrength = idx == 0 ? 0.65f : 1.00f,
                ReflectionIntensity = reflInt,
                ShadowStrength = shadows ? 0.92f : 0.00f,
                DynamicWaveStrength = dynamic ? 1.00f : 0.00f,
                WaterIor = FluidOpticsAndViscosityMath.DefaultWaterIor,
                Viscosity = FluidOpticsAndViscosityMath.DefaultWaterViscosity
            };
        }

        /// <summary>
        /// Advances the 40 FPS target auto-scaler by deltaTime and returns true when ActiveTier changed.
        /// Uses exponential FPS smoothing + hold timers so single-frame hitches never drop quality.
        /// </summary>
        public static bool StepAdaptiveFps(ref AdaptiveFpsState state, float deltaTime, AdaptiveFpsConfig cfg)
        {
            float dt = Mathf.Clamp(deltaTime, 0.0005f, 0.25f);
            float instantFps = 1.0f / dt;
            float alpha = 1.0f - Mathf.Exp(-dt * 4.5f);
            state.SmoothedFps = state.ElapsedSeconds <= 0.001f
                ? instantFps
                : Mathf.Lerp(state.SmoothedFps, instantFps, alpha);
            state.ElapsedSeconds += dt;

            if (!state.AutoEnabled || state.ElapsedSeconds < cfg.WarmupSeconds)
            {
                state.LowFpsHoldSeconds = 0.0f;
                state.HighFpsHoldSeconds = 0.0f;
                return false;
            }

            if (state.SmoothedFps < cfg.TargetMinFps)
            {
                return TryDowngradeTier(ref state, dt, cfg);
            }

            state.LowFpsHoldSeconds = 0.0f;
            return TryUpgradeTier(ref state, dt, cfg);
        }

        private static bool TryDowngradeTier(ref AdaptiveFpsState state, float dt, AdaptiveFpsConfig cfg)
        {
            state.HighFpsHoldSeconds = 0.0f;
            state.LowFpsHoldSeconds += dt;
            if (state.LowFpsHoldSeconds < cfg.DowngradeHoldSeconds || state.ActiveTier <= WaterQualityTier.Potato)
            {
                return false;
            }

            state.ActiveTier = (WaterQualityTier)((int)state.ActiveTier - 1);
            state.LowFpsHoldSeconds = 0.0f;
            return true;
        }

        private static bool TryUpgradeTier(ref AdaptiveFpsState state, float dt, AdaptiveFpsConfig cfg)
        {
            if (state.SmoothedFps < cfg.UpgradeHysteresisFps || state.ActiveTier >= cfg.MaxAutoTier)
            {
                state.HighFpsHoldSeconds = 0.0f;
                return false;
            }

            state.HighFpsHoldSeconds += dt;
            if (state.HighFpsHoldSeconds < cfg.UpgradeHoldSeconds) return false;
            state.ActiveTier = (WaterQualityTier)((int)state.ActiveTier + 1);
            state.HighFpsHoldSeconds = 0.0f;
            return true;
        }
    }
}
