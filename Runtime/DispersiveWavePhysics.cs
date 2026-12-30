using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Pure deterministic fluid-wave physics and algebraic fast-math kernels mirrored in WoterWavePhysics.cginc:
    /// - C^2-continuous [3/2] Pade rational tanh(kH) for finite-depth dispersion
    /// - Deep-to-shallow capillary-gravity dispersion omega(k) = sqrt((g*k + (sigma/rho)*k^3) * tanh(k*H))
    /// - Full-rate FMA minimax FastSinCosCycles on [-0.5, 0.5] cycles
    /// - 2nd-order small-angle phase perturbation rotor (sin(d) ~ d, cos(d) ~ 1 - d^2/2)
    /// - Chebyshev 2nd & 3rd Stokes nonlinear harmonics + analytical 2D Hessian Jacobian caustics
    /// </summary>
    public static class DispersiveWavePhysics
    {
        public const float Gravity = 9.80665f;
        public const float WaterSurfaceTensionOverDensity = 7.28e-5f;

        /// <summary>
        /// Lambert [5/4] Pade rational approximant for tanh(x): x*(945 + 105*x^2 + x^4) / (945 + 420*x^2 + 15*x^4),
        /// clamped at |x| >= 3.7. Matches Taylor series to O(x^11) at x = 0 with max error &lt; 0.0014 across (-inf, +inf).
        /// </summary>
        public static float FastPadeTanh(float x)
        {
            float absX = Mathf.Abs(x);
            if (absX >= 3.7f)
            {
                return x >= 0.0f ? 1.0f : -1.0f;
            }

            float x2 = absX * absX;
            float num = absX * (945.0f + x2 * (105.0f + x2));
            float den = 945.0f + x2 * (420.0f + 15.0f * x2);
            float mag = Mathf.Min(1.0f, num / den);
            return x >= 0.0f ? mag : -mag;
        }

        /// <summary>
        /// Full capillary-gravity wave angular frequency rad/s for wavenumber k (rad/m) and basin depth H (m).
        /// </summary>
        public static float CapillaryGravityOmega(float wavenumberRadPerMeter, float depthMeters)
        {
            float k = Mathf.Max(wavenumberRadPerMeter, 0.0f);
            float h = Mathf.Max(depthMeters, 0.01f);
            float restoring = Gravity * k + WaterSurfaceTensionOverDensity * k * k * k;
            return Mathf.Sqrt(restoring * FastPadeTanh(k * h));
        }

        /// <summary>
        /// Branchless FMA parabolic-polish sine and cosine on normalized cycle phase in [-0.5, +0.5] (1 cycle = 2*pi rad).
        /// Avoids GPU Special Function Unit (SFU) bottlenecks when summing 16 dispersive modes.
        /// </summary>
        public static Vector2 FastSinCosCycles(float rawCycles)
        {
            float sPhase = WrapToHalfCycle(rawCycles);
            float cPhase = WrapToHalfCycle(rawCycles + 0.25f);
            return new Vector2(EvalParabolicSine(cPhase), EvalParabolicSine(sPhase));
        }

        /// <summary>
        /// 2nd-order small-angle rotor for |deltaRad| &lt;&lt; 1: sin(d) ~ d, cos(d) ~ 1 - 0.5*d^2.
        /// Perturbs (cos(theta), sin(theta)) by deltaRad using 4 FMA ops and zero trigonometric calls.
        /// </summary>
        public static Vector2 SmallAnglePerturbCosSin(Vector2 baseCosSin, float deltaRad)
        {
            float cosDelta = 1.0f - 0.5f * deltaRad * deltaRad;
            float cosOut = baseCosSin.x * cosDelta - baseCosSin.y * deltaRad;
            float sinOut = baseCosSin.y * cosDelta + baseCosSin.x * deltaRad;
            return new Vector2(cosOut, sinOut);
        }

        /// <summary>
        /// Evaluates Stokes 1st + 2nd + 3rd harmonic wave profile (height, d/dTheta, d^2/dTheta^2)
        /// purely from fundamental (cosTheta, sinTheta) via Chebyshev double/triple-angle identities.
        /// </summary>
        public static Vector3 EvaluateStokesHarmonicDerivatives(Vector2 cosSin, float amplitude, float steepness)
        {
            float c1 = cosSin.x;
            float s1 = cosSin.y;

            float b2 = 0.5f * steepness;
            float b3 = 0.22f * steepness * steepness;

            float c2 = 2.0f * c1 * c1 - 1.0f;
            float s2 = 2.0f * s1 * c1;
            float c3 = c1 * (4.0f * c1 * c1 - 3.0f);
            float s3 = s1 * (3.0f - 4.0f * s1 * s1);

            float h = amplitude * (c1 + b2 * c2 + b3 * c3);
            float dh = -amplitude * (s1 + 2.0f * b2 * s2 + 3.0f * b3 * s3);
            float d2h = -amplitude * (c1 + 4.0f * b2 * c2 + 9.0f * b3 * c3);
            return new Vector3(h, dh, d2h);
        }

        /// <summary>
        /// Analytical 2D Hessian Jacobian caustic irradiance I(J) using small-slope Snell refraction
        /// J = (1 + kappa * h_xx) * (1 + kappa * h_zz) - kappa^2 * h_xz^2, with kappa = depth * (1 - n_air/n_water).
        /// Convex wave crests (h_xx, h_zz &lt; 0) drive J -> 0 (bright caustic filaments); concave troughs drive J > 1 (dark basins).
        /// </summary>
        public static float EvaluateHessianCausticIrradiance(Vector3 hessianXxz, float opticalKappa)
        {
            float j11 = 1.0f + opticalKappa * hessianXxz.x;
            float j22 = 1.0f + opticalKappa * hessianXxz.y;
            float j12 = opticalKappa * hessianXxz.z;
            float jacobian = j11 * j22 - j12 * j12;

            const float cuspSoftness = 0.14f;
            float posJ = 0.5f * (jacobian + Mathf.Sqrt(jacobian * jacobian + cuspSoftness * cuspSoftness));
            return 1.03f / (posJ + 0.03f);
        }

        private static float WrapToHalfCycle(float cycles)
        {
            float shifted = cycles + 0.5f;
            return (shifted - Mathf.Floor(shifted)) - 0.5f;
        }

        private static float EvalParabolicSine(float c)
        {
            float y = 8.0f * c * (1.0f - 2.0f * Mathf.Abs(c));
            return y * (0.225f * (Mathf.Abs(y) - 1.0f) + 1.0f);
        }
    }
}
