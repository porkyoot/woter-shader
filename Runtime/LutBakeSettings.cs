using System;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Immutable physical parameters for baking the 4-channel water surface gradient and Snell caustic LUT.
    /// Channels: R = dh/dx slope, G = dh/dz slope, B = normalized height h, A = sqrt-encoded Snell caustic irradiance.
    /// </summary>
    [Serializable]
    public readonly struct LutBakeSettings
    {
        public int Resolution { get; }
        public int Seed { get; }
        public float PeakWaveCycles { get; }
        public float CapillaryCutoffCycles { get; }
        public float TargetPeakSlope { get; }
        public float MaxEncodedSlope { get; }
        public float Choppiness { get; }
        public float WaterIor { get; }
        public float CausticOpticalDepth { get; }
        public float MaxCausticIrradiance { get; }
        public float WindAngleRadians { get; }
        public float WindAnisotropy { get; }

        /// <param name="resolutionAndSeed">x = power-of-two resolution, y = deterministic PRNG seed.</param>
        /// <param name="spectrumAndWind">x = peak cycles, y = cutoff cycles, z = wind angle (rad), w = wind anisotropy [0..1].</param>
        /// <param name="slopeAndChop">x = target p99 slope, y = max encoded slope, z = Gerstner choppiness.</param>
        /// <param name="optics">x = water IOR (~1.3333), y = caustic focal depth, z = max caustic irradiance.</param>
        public LutBakeSettings(
            Vector2Int resolutionAndSeed,
            Vector4 spectrumAndWind,
            Vector3 slopeAndChop,
            Vector3 optics)
        {
            Resolution = ValidatePowerOfTwo(resolutionAndSeed.x);
            Seed = resolutionAndSeed.y;
            PeakWaveCycles = Mathf.Max(1.0f, spectrumAndWind.x);
            CapillaryCutoffCycles = Mathf.Max(PeakWaveCycles + 1.0f, spectrumAndWind.y);
            WindAngleRadians = spectrumAndWind.z;
            WindAnisotropy = Mathf.Clamp01(spectrumAndWind.w);
            TargetPeakSlope = Mathf.Clamp(slopeAndChop.x, 0.02f, 0.85f);
            MaxEncodedSlope = Mathf.Max(TargetPeakSlope * 1.1f, slopeAndChop.y);
            Choppiness = Mathf.Clamp(slopeAndChop.z, 0.0f, 0.85f);
            WaterIor = Mathf.Clamp(optics.x, 1.05f, 2.5f);
            CausticOpticalDepth = Mathf.Max(0.01f, optics.y);
            MaxCausticIrradiance = Mathf.Max(1.5f, optics.z);
        }

        public static LutBakeSettings Default => WithResolution(512, 133742);

        public static LutBakeSettings WithResolution(int resolution, int seed = 133742)
        {
            return new LutBakeSettings(
                new Vector2Int(resolution, seed),
                new Vector4(4.5f, 26.0f, 0.55f, 0.28f),
                new Vector3(0.30f, 0.45f, 0.58f),
                new Vector3(1.3333f, 0.22f, 4.0f));
        }

        private static int ValidatePowerOfTwo(int resolution)
        {
            if (resolution < 16 || resolution > 4096 || (resolution & (resolution - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resolution),
                    "LUT resolution must be a power of two between 16 and 4096.");
            }

            return resolution;
        }
    }
}
