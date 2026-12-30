using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterWaveInteractorTests
    {
        [Test]
        public void TrySampleWakeSegment_EmitsContinuousSegmentWhenMovingAndSkipsWhenStationaryOrOutOfWater()
        {
            GameObject go = new GameObject("__TestInteractor__");
            try
            {
                WoterWaveInteractor interactor = go.AddComponent<WoterWaveInteractor>();
                Vector4 bounds = DynamicWaveSimulationCore.PackPoolBounds(Vector2.zero, new Vector2(12.0f, 12.0f));

                go.transform.position = new Vector3(0.0f, 0.0f, 0.0f);
                interactor.ResetTracking(go.transform.position);

                Assert.IsFalse(interactor.TrySampleWakeSegment(bounds, 0.0f, out _), "Stationary object must not emit.");

                go.transform.position = new Vector3(1.2f, 0.0f, 0.4f);
                Assert.IsTrue(interactor.TrySampleWakeSegment(bounds, 0.0f, out SweptWakeSegment seg));
                Assert.Greater((seg.CurrUv - seg.PrevUv).magnitude, 0.05f);

                go.transform.position = new Vector3(2.2f, 4.0f, 0.4f);
                Assert.IsFalse(interactor.TrySampleWakeSegment(bounds, 0.0f, out _),
                    "Object far above waterline must not emit wakes.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
