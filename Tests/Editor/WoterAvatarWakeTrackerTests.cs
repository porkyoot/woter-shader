using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterAvatarWakeTrackerTests
    {
        [Test]
        public void TryBuildBodyWakeSegment_EmitsForWadingPlayerAndIgnoresFlyingOrStationaryAvatars()
        {
            GameObject go = new GameObject("__TestAvatarWakeTracker__");
            try
            {
                WoterAvatarWakeTracker tracker = go.AddComponent<WoterAvatarWakeTracker>();
                WakeDomainSnapshot domain = new WakeDomainSnapshot
                {
                    PackedBounds = DynamicWaveSimulationCore.PackPoolBounds(new Vector2(0.0f, 9.5f), new Vector2(14.0f, 14.0f)),
                    WaterSurfaceY = -0.15f
                };

                Vector3 p0 = new Vector3(-1.0f, domain.WaterSurfaceY + 1.45f, 9.5f);
                Vector3 p1 = new Vector3(-0.3f, domain.WaterSurfaceY + 1.45f, 9.7f);
                Assert.IsTrue(tracker.TryBuildBodyWakeSegment(p0, p1, domain, out SweptWakeSegment seg));
                Assert.Greater((seg.CurrUv - seg.PrevUv).magnitude, 0.02f);
                Assert.Greater(seg.BowBias, 0.5f);

                Assert.IsFalse(tracker.TryBuildBodyWakeSegment(p1, p1, domain, out _));

                Vector3 high0 = new Vector3(-1.0f, domain.WaterSurfaceY + 5.0f, 9.5f);
                Vector3 high1 = new Vector3(0.0f, domain.WaterSurfaceY + 5.0f, 9.5f);
                Assert.IsFalse(tracker.TryBuildBodyWakeSegment(high0, high1, domain, out _));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
