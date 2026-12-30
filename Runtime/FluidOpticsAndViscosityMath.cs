using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Pure deterministic C# mirror of WoterFluidPhysics.cginc for dielectric Index of Refraction
    /// (default pure water n = 1.3333 at 20 C) and dynamic Liquid Viscosity (default pure water = 1.00 mPa*s).
    /// </summary>
    public static class FluidOpticsAndViscosityMath
    {
        public const float DefaultWaterIor = 1.3333f;
        public const float DefaultWaterViscosity = 1.00f;

        /// <summary>
        /// Stokes-Lamb short-wave chop attenuation weight (1.0 at water viscosity = 1.0).
        /// </summary>
        public static float ComputeViscousChopWeight(float viscosity)
        {
            float v = Mathf.Max(viscosity, 0.20f);
            return v >= 1.0f
                ? 1.0f / (1.0f + 0.85f * (v - 1.0f))
                : 1.0f + 0.25f * (1.0f - v);
        }

        /// <summary>
        /// Wave propagation speed adjusted for fluid viscosity (identity at water viscosity = 1.0).
        /// </summary>
        public static float ComputeViscousWaveSpeed(float baseWaveSpeed, float viscosity)
        {
            float v = Mathf.Max(viscosity, 0.20f);
            float factor = v >= 1.0f
                ? 1.0f / (1.0f + 0.30f * (v - 1.0f))
                : 1.0f + 0.15f * (1.0f - v);
            return baseWaveSpeed * factor;
        }

        /// <summary>
        /// Micro-roughness adjusted for capillary damping in thicker fluids (identity at water viscosity = 1.0).
        /// </summary>
        public static float ComputeViscousMicroRoughness(float baseRoughness, float viscosity)
        {
            float v = Mathf.Max(viscosity, 0.20f);
            float scale = v >= 1.0f
                ? 1.0f / (1.0f + 0.18f * (v - 1.0f))
                : 1.0f + 0.10f * (1.0f - v);
            return Mathf.Clamp(baseRoughness * scale, 0.015f, 0.45f);
        }

        /// <summary>
        /// Scales 30 Hz Verlet wake retention by viscosity (identity baseDamping at water viscosity = 1.0).
        /// </summary>
        public static float ComputeViscousWakeDamping(float baseDamping, float viscosity)
        {
            float clampedBase = Mathf.Clamp(baseDamping, 0.85f, 0.997f);
            float v = Mathf.Clamp(viscosity, 0.20f, 5.00f);
            float loss = (1.0f - clampedBase) * v;
            return Mathf.Clamp(1.0f - loss, 0.80f, 0.998f);
        }

        /// <summary>
        /// Refractive caustic focusing power normalized to pure water (n = 1.3333 -> 1.0, n = 1.00 -> 0.0).
        /// </summary>
        public static float ComputeIorCausticGain(float waterIor)
        {
            float n = Mathf.Clamp(waterIor, 1.00f, 2.20f);
            float bend = Mathf.Max(1.0f - (1.0f / Mathf.Max(n, 1.0001f)), 0.0f);
            return Mathf.Clamp(bend * 4.0003f, 0.0f, 2.25f);
        }

        /// <summary>
        /// Dielectric reflected wall/ceiling bounce gain normalized to pure water (n = 1.3333 -> 1.0, n = 1.00 -> 0.0).
        /// </summary>
        public static float ComputeIorBounceGain(float waterIor)
        {
            float n = Mathf.Clamp(waterIor, 1.00f, 2.20f);
            float norm = Mathf.Max((n - 1.0f) * 3.0003f, 0.0f);
            float gain = norm <= 1.0f ? norm : (1.0f + 0.35f * (norm - 1.0f));
            return Mathf.Clamp(gain, 0.0f, 1.85f);
        }
    }
}
