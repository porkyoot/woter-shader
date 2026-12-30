using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Compile-time reflection pipeline modes supported by Etoile/WoterShoder/DirectionalTint.
    /// </summary>
    public enum WoterReflectionMode
    {
        Probes = 0,
        FullMirror = 1
    }

    /// <summary>
    /// Pure deterministic planar-mirror reflection matrices, oblique water-plane frustum clipping,
    /// and VRChat layer masks (Water layer 4 excluded to prevent self-reflection).
    /// </summary>
    public static class PlanarReflectionMath
    {
        public const int WaterLayer = 4;
        public const int UiLayer = 5;
        public const int VrcPlayerLayer = 9;
        public const int VrcPlayerLocalLayer = 10;
        public const int VrcUiMenuLayer = 12;
        public const int VrcMirrorReflectionLayer = 18;

        /// <summary>
        /// Reflects only VRChat Avatar layers (Player 9, PlayerLocal 10, MirrorReflection 18) for hybrid mode.
        /// </summary>
        public static int ComputeAvatarOnlyLayerMask()
        {
            return (1 << VrcPlayerLayer) | (1 << VrcPlayerLocalLayer) | (1 << VrcMirrorReflectionLayer);
        }

        /// <summary>
        /// Reflects world, transparent FX, and avatars while excluding Water (4) and UI (5, 12).
        /// </summary>
        public static int ComputeFullMirrorLayerMask()
        {
            int excluded = (1 << WaterLayer) | (1 << UiLayer) | (1 << VrcUiMenuLayer);
            return ~excluded;
        }

        /// <summary>
        /// Builds the 4x4 Householder reflection matrix across plane (planePoint, planeNormal).
        /// </summary>
        public static Matrix4x4 CalculateReflectionMatrix(Vector3 planePoint, Vector3 planeNormal)
        {
            Vector3 n = planeNormal.normalized;
            float d = -Vector3.Dot(n, planePoint);

            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1.0f - 2.0f * n.x * n.x;
            m.m01 = -2.0f * n.x * n.y;
            m.m02 = -2.0f * n.x * n.z;
            m.m03 = -2.0f * d * n.x;

            m.m10 = -2.0f * n.y * n.x;
            m.m11 = 1.0f - 2.0f * n.y * n.y;
            m.m12 = -2.0f * n.y * n.z;
            m.m13 = -2.0f * d * n.y;

            m.m20 = -2.0f * n.z * n.x;
            m.m21 = -2.0f * n.z * n.y;
            m.m22 = 1.0f - 2.0f * n.z * n.z;
            m.m23 = -2.0f * d * n.z;
            return m;
        }

        /// <summary>
        /// Transforms the water reflection plane into mirror-camera space for oblique near-plane clipping
        /// so submerged geometry below the water surface never leaks into above-water planar reflections.
        /// </summary>
        public static Vector4 CalculateCameraSpaceClipPlane(
            Matrix4x4 worldToCameraMatrix,
            Vector3 planePoint,
            Vector3 planeNormal,
            float clipPlaneOffset = 0.02f)
        {
            Vector3 n = planeNormal.normalized;
            Vector3 offsetPos = planePoint + n * clipPlaneOffset;
            Vector3 cPos = worldToCameraMatrix.MultiplyPoint(offsetPos);
            Vector3 cNormal = worldToCameraMatrix.MultiplyVector(n).normalized;
            return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPos, cNormal));
        }

        /// <summary>
        /// Per-pixel smooth containment weight in [0, 1] for a finite Box-Projected Reflection Probe volume.
        /// Mirrors EvaluateWoterProbeContainment in WoterReflections.cginc to prevent ghost projections outside the box.
        /// </summary>
        public static float EvaluateBoxContainmentWeight(Vector3 worldPos, Bounds probeBounds)
        {
            Vector3 half = new Vector3(
                Mathf.Max(probeBounds.extents.x, 0.05f),
                Mathf.Max(probeBounds.extents.y, 0.05f),
                Mathf.Max(probeBounds.extents.z, 0.05f));
            Vector3 delta = worldPos - probeBounds.center;
            float edgeRatio = Mathf.Max(
                Mathf.Abs(delta.x) / half.x,
                Mathf.Max(Mathf.Abs(delta.y) / half.y, Mathf.Abs(delta.z) / half.z));
            float t = Mathf.Clamp01((edgeRatio - 0.88f) / 0.12f);
            return 1.0f - (t * t * (3.0f - 2.0f * t));
        }

        /// <summary>
        /// Forward-only box-projected cubemap direction (clamped position and non-negative slab distance).
        /// Mirrors WoterBoxProjectDirection in WoterReflections.cginc.
        /// </summary>
        public static Vector3 ComputeBoxProjectedDirection(
            Vector3 worldPos,
            Vector3 reflDir,
            Vector3 probePos,
            Bounds probeBounds)
        {
            Vector3 bMin = probeBounds.min;
            Vector3 bMax = probeBounds.max;
            Vector3 clamped = new Vector3(
                Mathf.Clamp(worldPos.x, bMin.x, bMax.x),
                Mathf.Clamp(worldPos.y, bMin.y, bMax.y),
                Mathf.Clamp(worldPos.z, bMin.z, bMax.z));
            Vector3 safe = new Vector3(
                Mathf.Abs(reflDir.x) < 1e-5f ? 1e-5f : reflDir.x,
                Mathf.Abs(reflDir.y) < 1e-5f ? 1e-5f : reflDir.y,
                Mathf.Abs(reflDir.z) < 1e-5f ? 1e-5f : reflDir.z).normalized;

            float tx = ((safe.x > 0.0f ? bMax.x : bMin.x) - clamped.x) / safe.x;
            float ty = ((safe.y > 0.0f ? bMax.y : bMin.y) - clamped.y) / safe.y;
            float tz = ((safe.z > 0.0f ? bMax.z : bMin.z) - clamped.z) / safe.z;
            float dist = Mathf.Max(Mathf.Min(tx, Mathf.Min(ty, tz)), 0.0f);
            return (clamped + safe * dist) - probePos;
        }
    }
}
