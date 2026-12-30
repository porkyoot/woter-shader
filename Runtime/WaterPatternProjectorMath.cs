using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Projection strategies for WoterShoder's indoor pool wall/ceiling caustic projector.
    /// </summary>
    public enum WoterProjectorMode
    {
        DepthVolume = 0,
        SurfaceOverlay = 1
    }

    /// <summary>
    /// Pure deterministic geometric optics for upward reflected water catacaustics on indoor pool
    /// walls, columns, and ceilings (mirrored in WoterCausticProjectorPasses.cginc).
    /// </summary>
    public static class WaterPatternProjectorMath
    {
        /// <summary>
        /// Intersects a ray tracing backward from a wall/ceiling point above water along the reflected
        /// sun/light direction onto the horizontal water surface plane y = waterSurfaceY.
        /// </summary>
        public static Vector2 ProjectWallPointToWaterPlaneXz(
            Vector3 worldPoint,
            float waterSurfaceY,
            Vector3 incomingLightDir,
            Vector3 surfaceNormal)
        {
            float heightAboveWater = Mathf.Max(0.0f, worldPoint.y - waterSurfaceY);
            Vector3 lightDir = incomingLightDir.sqrMagnitude > 1e-6f ? incomingLightDir.normalized : Vector3.up;
            float reflY = Mathf.Max(Mathf.Abs(lightDir.y), 0.35f);
            float verticalWallWeight = 1.0f - Mathf.Clamp01(Mathf.Abs(surfaceNormal.y));

            // Orthogonal wall projection prevents diagonal streaking on side walls while keeping ceiling shift physical.
            float sunWeight = Mathf.Lerp(0.75f, 0.28f, verticalWallWeight);
            Vector2 sunShift = new Vector2(lightDir.x, lightDir.z) * (heightAboveWater / reflY * sunWeight);
            Vector2 wallOrtho = new Vector2(-surfaceNormal.x, -surfaceNormal.z) * (heightAboveWater * 0.90f * verticalWallWeight);
            return new Vector2(worldPoint.x, worldPoint.z) + sunShift + wallOrtho;
        }

        /// <summary>
        /// Evaluates directional upward-bounce alignment: ceilings and pool-facing walls receive light;
        /// back-facing pillars and upward-facing dry decks facing away from the water are cleanly masked out.
        /// </summary>
        public static float EvaluateBounceAlignment(Vector3 surfaceNormal, Vector3 incomingLightDir, float normalCutoff)
        {
            Vector3 n = surfaceNormal.sqrMagnitude > 1e-6f ? surfaceNormal.normalized : Vector3.down;
            Vector3 l = incomingLightDir.sqrMagnitude > 1e-6f ? incomingLightDir.normalized : Vector3.up;

            // Photon travels upward along R = (-L.x, +|L.y|, -L.z); surface faces photon when dot(N, -R) > 0.
            Vector3 toWaterLight = new Vector3(l.x, -Mathf.Max(Mathf.Abs(l.y), 0.30f), l.z).normalized;
            float sunBounce = Mathf.Clamp01(Vector3.Dot(n, toWaterLight));
            float diffuseUpBounce = Mathf.Clamp01(Vector3.Dot(n, Vector3.down) * 0.65f + (1.0f - Mathf.Abs(n.y)) * 0.55f);
            float combined = Mathf.Max(sunBounce, diffuseUpBounce * 0.85f);

            // Suppress upward-facing dry floors (n.y > 0.55) so reflected ceiling caustics stay on walls/ceilings.
            float nonFloorMask = 1.0f - HlslSmoothStep(0.35f, 0.72f, n.y);
            return HlslSmoothStep(normalCutoff, Mathf.Min(normalCutoff + 0.35f, 1.0f), combined) * nonFloorMask;
        }

        /// <summary>
        /// Computes smooth 3D bounding-box edge attenuation inside local unit cube [-0.5, +0.5]^3
        /// combined with waterline contact fade and inverse-distance ceiling height attenuation.
        /// </summary>
        public static float EvaluateVolumeFalloff(
            Vector3 localCubePos,
            float heightAboveWater,
            float edgeSoftness,
            float heightAttenuation)
        {
            if (heightAboveWater <= 0.0f) return 0.0f;
            float softness = Mathf.Max(edgeSoftness, 0.01f);

            float fadeX = Mathf.Clamp01((0.5f - Mathf.Abs(localCubePos.x)) / softness);
            float fadeY = Mathf.Clamp01((0.5f - Mathf.Abs(localCubePos.y)) / softness);
            float fadeZ = Mathf.Clamp01((0.5f - Mathf.Abs(localCubePos.z)) / softness);
            float boxMask = fadeX * fadeY * fadeZ;

            float waterlineFade = HlslSmoothStep(0.0f, 0.14f, heightAboveWater);
            float heightDecay = 1.0f / (1.0f + heightAboveWater * heightAboveWater * Mathf.Max(heightAttenuation, 0.0f));
            return boxMask * waterlineFade * heightDecay;
        }

        private static float HlslSmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 1e-6f));
            return t * t * (3.0f - 2.0f * t);
        }
    }
}
