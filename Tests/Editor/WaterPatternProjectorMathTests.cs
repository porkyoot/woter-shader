using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WaterPatternProjectorMathTests
    {
        [Test]
        public void ProjectWallPointToWaterPlaneXz_TracesReflectedLightRayBackToWaterSurface()
        {
            Vector3 sunDir = new Vector3(0.0f, 0.7071068f, 0.7071068f);
            Vector3 ceilingPoint = new Vector3(2.0f, 3.0f, 4.0f);
            Vector2 hit = WaterPatternProjectorMath.ProjectWallPointToWaterPlaneXz(
                ceilingPoint, waterSurfaceY: 0.0f, incomingLightDir: sunDir, surfaceNormal: Vector3.down);

            // At 45-degree sun on horizontal ceiling, h / Ly * Lz * 0.75 = 3.0 * 0.75 = 2.25m shift along +Z.
            Assert.AreEqual(2.0f, hit.x, 1e-3f);
            Assert.AreEqual(6.25f, hit.y, 1e-3f);
        }

        [Test]
        public void BounceAlignmentAndVolumeFalloff_IlluminateWallsAndCeilingsWhileMaskingFloorsAndUnderwater()
        {
            Vector3 sunDir = new Vector3(0.0f, 0.8f, 0.6f).normalized;
            float ceilingAlign = WaterPatternProjectorMath.EvaluateBounceAlignment(Vector3.down, sunDir, 0.1f);
            float wallAlign = WaterPatternProjectorMath.EvaluateBounceAlignment(Vector3.right, sunDir, 0.1f);
            float dryFloorAlign = WaterPatternProjectorMath.EvaluateBounceAlignment(Vector3.up, sunDir, 0.1f);

            Assert.Greater(ceilingAlign, 0.75f, "Ceilings facing downward toward water must receive strong caustics.");
            Assert.Greater(wallAlign, 0.45f, "Vertical pool walls must receive reflected caustics.");
            Assert.AreEqual(0.0f, dryFloorAlign, 1e-4f, "Upward-facing dry floors must not receive ceiling bounce.");

            float underwater = WaterPatternProjectorMath.EvaluateVolumeFalloff(Vector3.zero, -0.1f, 0.15f, 0.04f);
            float nearWater = WaterPatternProjectorMath.EvaluateVolumeFalloff(Vector3.zero, 0.8f, 0.15f, 0.04f);
            float highCeiling = WaterPatternProjectorMath.EvaluateVolumeFalloff(Vector3.zero, 5.0f, 0.15f, 0.04f);
            float outsideBox = WaterPatternProjectorMath.EvaluateVolumeFalloff(new Vector3(0.6f, 0f, 0f), 1.0f, 0.15f, 0.04f);

            Assert.AreEqual(0.0f, underwater, 1e-5f);
            Assert.AreEqual(0.0f, outsideBox, 1e-5f);
            Assert.Greater(nearWater, highCeiling * 1.5f, "Height attenuation must soften higher ceilings smoothly.");
        }
    }
}
