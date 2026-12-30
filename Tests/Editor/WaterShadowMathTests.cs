using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WaterShadowMathTests
    {
        [Test]
        public void BuildSunShadowFrame_MapsDomainCenterToUvMidpointAndMonotonicDepthAlongSunRay()
        {
            Vector3 center = new Vector3(2.0f, -0.15f, 6.0f);
            Vector3 sunFwd = new Vector3(0.3f, -0.8f, 0.5f).normalized;
            SunOrthoShadowFrame frame = WaterShadowMath.BuildSunShadowFrame(center, 12.0f, sunFwd);

            Vector3 centerSc = frame.WorldToShadowUvZ.MultiplyPoint3x4(center);
            Vector3 upstreamSc = frame.WorldToShadowUvZ.MultiplyPoint3x4(center - sunFwd * 4.0f);

            Assert.AreEqual(0.5f, centerSc.x, 1e-4f);
            Assert.AreEqual(0.5f, centerSc.y, 1e-4f);
            Assert.AreEqual(0.5f, centerSc.z, 1e-4f);
            Assert.Less(upstreamSc.z, centerSc.z, "Occluder closer to the Sun must have smaller linear depth.");
        }

        [Test]
        public void ComputeJitteredSunForwardAndLocalBakedLight_RespectConeAndRangeLimits()
        {
            Vector3 baseFwd = new Vector3(0.0f, -1.0f, 0.0f);
            for (int i = 0; i < 12; i++)
            {
                Vector3 jittered = WaterShadowMath.ComputeJitteredSunForward(baseFwd, i, 12, 2.0f);
                Assert.LessOrEqual(Vector3.Angle(baseFwd, jittered), 2.1f);
            }

            GameObject go = new GameObject("__TestBakedPtLight__");
            try
            {
                Light pt = go.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 5.0f;
                pt.intensity = 2.0f;
                go.transform.position = new Vector3(0.0f, 1.5f, 0.0f);

                float nearLum = WaterShadowMath.EvaluateLocalBakedLightLuminance(pt, Vector3.zero);
                float farLum = WaterShadowMath.EvaluateLocalBakedLightLuminance(pt, new Vector3(10.0f, 0.0f, 0.0f));
                Assert.Greater(nearLum, 0.1f);
                Assert.AreEqual(0.0f, farLum, 1e-6f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
