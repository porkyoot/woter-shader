using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class PlanarReflectionMathTests
    {
        [Test]
        public void CalculateReflectionMatrix_IsInvolutoryAndReflectsAcrossWaterElevation()
        {
            Vector3 planePoint = new Vector3(0.0f, -0.15f, 0.0f);
            Matrix4x4 refl = PlanarReflectionMath.CalculateReflectionMatrix(planePoint, Vector3.up);

            // Householder reflection involution: R * R == I.
            Matrix4x4 product = refl * refl;
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    float expected = r == c ? 1.0f : 0.0f;
                    Assert.AreEqual(expected, product[r, c], 1e-5f);
                }
            }

            // Point 1.15m above water (-0.15 + 1.15 = +1.00) reflects to 1.15m below water (-0.15 - 1.15 = -1.30).
            Vector3 reflected = refl.MultiplyPoint(new Vector3(3.0f, 1.00f, -2.0f));
            Assert.AreEqual(3.0f, reflected.x, 1e-5f);
            Assert.AreEqual(-1.30f, reflected.y, 1e-5f);
            Assert.AreEqual(-2.0f, reflected.z, 1e-5f);
        }

        [Test]
        public void LayerMasksAndClipPlane_IsolateAvatarsAndExcludeWaterLayerFromSelfReflection()
        {
            int avatarMask = PlanarReflectionMath.ComputeAvatarOnlyLayerMask();
            int fullMask = PlanarReflectionMath.ComputeFullMirrorLayerMask();

            Assert.AreNotEqual(0, avatarMask & (1 << PlanarReflectionMath.VrcPlayerLayer));
            Assert.AreNotEqual(0, avatarMask & (1 << PlanarReflectionMath.VrcPlayerLocalLayer));
            Assert.AreEqual(0, avatarMask & (1 << 0), "Avatar-only mirror mask must exclude Default world geometry.");
            Assert.AreEqual(0, fullMask & (1 << PlanarReflectionMath.WaterLayer), "Full mirror mask must exclude Water layer 4.");

            Vector4 clip = PlanarReflectionMath.CalculateCameraSpaceClipPlane(
                Matrix4x4.identity, Vector3.zero, Vector3.up, 0.05f);
            Assert.AreEqual(1.0f, clip.y, 1e-5f);
            Assert.AreEqual(-0.05f, clip.w, 1e-5f);
        }

        [Test]
        public void BoxContainmentAndProjection_ZeroOutOutsideBoxAndNeverFlipRaysBackwardsFarFromOrigin()
        {
            Bounds pavilionBox = new Bounds(new Vector3(0.0f, 2.0f, 10.4f), new Vector3(10.6f, 4.8f, 8.6f));
            Vector3 probePos = new Vector3(0.0f, 0.25f, 10.4f);

            // Inside pavilion -> full containment; outside pavilion or far from (0,0,0) -> exact 0.0.
            Assert.AreEqual(1.0f, PlanarReflectionMath.EvaluateBoxContainmentWeight(new Vector3(0.0f, 0.0f, 10.4f), pavilionBox), 1e-5f);
            Assert.AreEqual(0.0f, PlanarReflectionMath.EvaluateBoxContainmentWeight(new Vector3(-10.5f, 0.0f, 8.0f), pavilionBox), 1e-5f);
            Assert.AreEqual(0.0f, PlanarReflectionMath.EvaluateBoxContainmentWeight(new Vector3(-35.0f, 0.0f, -25.0f), pavilionBox), 1e-5f);

            // Even far outside the box, forward-clamped box projection never flips the reflection ray backwards.
            Vector3 reflDir = new Vector3(-0.35f, 0.22f, -0.91f).normalized;
            Vector3 projected = PlanarReflectionMath.ComputeBoxProjectedDirection(
                new Vector3(-35.0f, 0.0f, -25.0f), reflDir, probePos, pavilionBox);
            Assert.Greater(Vector3.Dot(projected.normalized, reflDir), 0.2f,
                "Projected direction must remain in the forward reflection hemisphere, never inverted.");
        }
    }
}
