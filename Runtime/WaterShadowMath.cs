using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Compile-time shadow & baked-lighting modes shared across Surface, Underwater Caustic Floor,
    /// and Indoor Pool Wall/Ceiling Pattern Projector shaders.
    /// </summary>
    public enum WoterShadowMode
    {
        Off = 0,
        Realtime = 1,
        Baked = 2,
        RealtimeAndBaked = 3
    }

    public struct SunOrthoShadowFrame
    {
        public Vector3 CameraPosition;
        public Quaternion CameraRotation;
        public float OrthoHalfSize;
        public float FarClip;
        public Matrix4x4 WorldToShadowUvZ;
    }

    /// <summary>
    /// Pure deterministic math for orthographic sun-shadow projection matrices, Vogel-disk solar penumbra
    /// sampling offsets, and analytical baked Point/Spot light evaluation on the water plane.
    /// </summary>
    public static class WaterShadowMath
    {
        private const float GoldenAngleRad = 2.39996323f;

        public static Vector4 PackDomainBounds(Vector2 centerXz, Vector2 sizeXz)
        {
            return DynamicWaveSimulationCore.PackPoolBounds(centerXz, sizeXz);
        }

        /// <summary>
        /// Builds a tight orthographic Sun camera frame and world -> (u, v, normLinearDepth) matrix
        /// covering a water domain of radius domainHalfExtent around domainCenter.
        /// </summary>
        public static SunOrthoShadowFrame BuildSunShadowFrame(
            Vector3 domainCenter,
            float domainHalfExtent,
            Vector3 sunForwardWorld)
        {
            Vector3 fwd = sunForwardWorld.sqrMagnitude > 1e-6f
                ? sunForwardWorld.normalized
                : new Vector3(0.32f, -0.82f, 0.47f).normalized;
            if (fwd.y > -0.08f) fwd = new Vector3(fwd.x, -0.25f, fwd.z).normalized;

            float radius = Mathf.Max(domainHalfExtent, 2.0f);
            float pullBack = radius * 2.2f + 16.0f;
            float farClip = pullBack * 2.0f;

            Vector3 upRef = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.96f ? Vector3.forward : Vector3.up;
            Quaternion rot = Quaternion.LookRotation(fwd, upRef);
            Vector3 camPos = domainCenter - fwd * pullBack;

            Matrix4x4 worldToLocal = Matrix4x4.TRS(camPos, rot, Vector3.one).inverse;
            float invSpan = 0.5f / radius;

            Matrix4x4 localToUvZ = Matrix4x4.identity;
            localToUvZ.m00 = invSpan;
            localToUvZ.m03 = 0.5f;
            localToUvZ.m11 = invSpan;
            localToUvZ.m13 = 0.5f;
            localToUvZ.m22 = 1.0f / farClip;
            localToUvZ.m23 = 0.0f;

            return new SunOrthoShadowFrame
            {
                CameraPosition = camPos,
                CameraRotation = rot,
                OrthoHalfSize = radius,
                FarClip = farClip,
                WorldToShadowUvZ = localToUvZ * worldToLocal
            };
        }

        /// <summary>
        /// Generates deterministic Vogel-disk angular jitter around sunForward for soft solar-disk penumbra baking.
        /// </summary>
        public static Vector3 ComputeJitteredSunForward(
            Vector3 sunForward,
            int sampleIndex,
            int totalSamples,
            float coneHalfAngleDeg)
        {
            Vector3 fwd = sunForward.normalized;
            if (totalSamples <= 1 || coneHalfAngleDeg <= 1e-4f) return fwd;

            float r = Mathf.Sqrt((sampleIndex + 0.5f) / totalSamples);
            float theta = sampleIndex * GoldenAngleRad;
            float tanCone = Mathf.Tan(coneHalfAngleDeg * Mathf.Deg2Rad);

            Vector3 upRef = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.96f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(upRef, fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right).normalized;

            Vector3 offset = (right * Mathf.Cos(theta) + up * Mathf.Sin(theta)) * (r * tanCone);
            return (fwd + offset).normalized;
        }

        /// <summary>
        /// Evaluates direct irradiance contribution of a Baked or Mixed Point/Spot light at a water-surface point.
        /// </summary>
        public static float EvaluateLocalBakedLightLuminance(Light light, Vector3 waterPoint)
        {
            if (light == null || light.type == LightType.Directional || light.range <= 0.05f) return 0.0f;

            Vector3 toLight = light.transform.position - waterPoint;
            float dist = toLight.magnitude;
            if (dist >= light.range) return 0.0f;

            Vector3 dir = dist > 1e-5f ? (toLight / dist) : Vector3.up;
            float ndotl = Mathf.Max(0.15f, dir.y);
            float normDist = dist / light.range;
            float window = Mathf.Clamp01(1.0f - normDist * normDist * normDist * normDist);
            float distAtten = (window * window) / (1.0f + dist * dist * 0.35f);

            float spotAtten = 1.0f;
            if (light.type == LightType.Spot)
            {
                float cosAngle = Vector3.Dot(-dir, light.transform.forward);
                float cosOuter = Mathf.Cos(light.spotAngle * 0.5f * Mathf.Deg2Rad);
                float cosInner = Mathf.Cos(light.spotAngle * 0.32f * Mathf.Deg2Rad);
                spotAtten = Mathf.Clamp01((cosAngle - cosOuter) / Mathf.Max(cosInner - cosOuter, 1e-4f));
            }

            Color c = light.color * light.intensity;
            float lum = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            return lum * ndotl * distAtten * spotAtten;
        }
    }
}
