using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Compile-time reflection pipeline modes supported by Etoile/WoterShoder/DirectionalTint.
    /// </summary>
    public enum WoterReflectionMode
    {
        Probes = 0,
        AvatarMirrorAndProbes = 1,
        FullMirror = 2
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
    }
}
