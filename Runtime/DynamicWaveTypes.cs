using System;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Immutable physical parameters for the bounded 2D dynamic water wave equation,
    /// mesh-edge reflection, viscous attenuation, and artificial auto-sleep fade-out.
    /// </summary>
    [Serializable]
    public struct DynamicWaveParams
    {
        [Range(0.05f, 0.42f)] public float PropagationSpeedSq;
        [Range(0.90f, 0.996f)] public float Damping;
        [Range(0.20f, 5.00f)] public float Viscosity;
        [Range(0.0f, 1.0f)] public float EdgeBounce;
        [Range(0.25f, 4.0f)] public float CausticFocusScale;
        [Range(1.0f, 15.0f)] public float AutoSleepSeconds;
        [Range(0.25f, 4.0f)] public float ArtificialFadeSeconds;

        public static DynamicWaveParams Default => new DynamicWaveParams
        {
            PropagationSpeedSq = 0.28f,
            Damping = 0.990f,
            Viscosity = FluidOpticsAndViscosityMath.DefaultWaterViscosity,
            EdgeBounce = 1.0f,
            CausticFocusScale = 2.00f,
            AutoSleepSeconds = 7.0f,
            ArtificialFadeSeconds = 1.8f
        };

        public DynamicWaveParams Clamped()
        {
            float sleep = Mathf.Max(0.5f, AutoSleepSeconds);
            float visc = Viscosity <= 0.001f
                ? FluidOpticsAndViscosityMath.DefaultWaterViscosity
                : Mathf.Clamp(Viscosity, 0.20f, 5.00f);
            return new DynamicWaveParams
            {
                PropagationSpeedSq = Mathf.Clamp(PropagationSpeedSq, 0.01f, 0.42f),
                Damping = Mathf.Clamp(Damping, 0.85f, 0.997f),
                Viscosity = visc,
                EdgeBounce = Mathf.Clamp01(EdgeBounce),
                CausticFocusScale = Mathf.Clamp(CausticFocusScale, 0.1f, 6.0f),
                AutoSleepSeconds = sleep,
                ArtificialFadeSeconds = Mathf.Clamp(ArtificialFadeSeconds, 0.1f, sleep)
            };
        }
    }

    /// <summary>
    /// Swept 2D capsule wake segment in normalized water-domain UV space [0, 1]^2.
    /// Eliminates disconnected circular rings at high speeds by stamping a continuous capsule + leading bow crest.
    /// </summary>
    public struct SweptWakeSegment
    {
        public Vector2 PrevUv;
        public Vector2 CurrUv;
        public float RadiusUv;
        public float Strength;
        public float BowBias;

        public Vector4 ToSegmentVector()
        {
            return new Vector4(PrevUv.x, PrevUv.y, CurrUv.x, CurrUv.y);
        }

        public Vector4 ToParamVector()
        {
            return new Vector4(
                Mathf.Max(RadiusUv, 0.005f),
                Mathf.Clamp(Strength, -2.0f, 2.0f),
                Mathf.Clamp(BowBias, 0.0f, 2.0f),
                1.0f);
        }
    }

    /// <summary>
    /// Mutable CPU reference wave-grid buffers for deterministic parity testing without raw tuples.
    /// </summary>
    public sealed class ReferenceWaveGrid
    {
        public int Size { get; }
        public float[] Curr { get; private set; }
        public float[] Prev { get; private set; }
        public float[] Next { get; private set; }

        public ReferenceWaveGrid(int size)
        {
            Size = Mathf.Max(size, 4);
            int len = Size * Size;
            Curr = new float[len];
            Prev = new float[len];
            Next = new float[len];
        }

        public void SwapAfterStep()
        {
            float[] oldPrev = Prev;
            Prev = Curr;
            Curr = Next;
            Next = oldPrev;
        }

        public float ComputeTotalAbsEnergy()
        {
            float sum = 0.0f;
            for (int i = 0; i < Curr.Length; i++) sum += Mathf.Abs(Curr[i]);
            return sum;
        }
    }
}
