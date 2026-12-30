using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDynamicWaveFieldTests
    {
        [Test]
        public void WaveField_WakesOnSegmentFadesOutAndDispatchesZeroBlitsWhileSleeping()
        {
            GameObject go = new GameObject("__TestWaveFieldUnit__");
            try
            {
                WoterDynamicWaveField field = go.AddComponent<WoterDynamicWaveField>();
                field.Resolution = 64;
                DynamicWaveParams cfg = DynamicWaveParams.Default;
                cfg.AutoSleepSeconds = 1.5f;
                cfg.ArtificialFadeSeconds = 0.5f;
                field.WaveParams = cfg;

                Assert.IsTrue(field.IsSleeping);
                field.StepSimulation(0.02f);
                Assert.AreEqual(0, field.TotalBlitDispatches, "Sleeping field must perform 0 GPU blits.");

                field.QueueWakeSegment(new SweptWakeSegment
                {
                    PrevUv = new Vector2(0.35f, 0.50f),
                    CurrUv = new Vector2(0.55f, 0.50f),
                    RadiusUv = 0.05f,
                    Strength = 0.40f,
                    BowBias = 1.20f
                });

                Assert.IsFalse(field.IsSleeping);
                field.StepSimulation(WoterDynamicWaveField.FixedStepSeconds);
                Assert.Greater(field.TotalBlitDispatches, 0);
                Assert.AreEqual(1.0f, field.CurrentFade, 1e-4f);

                for (int i = 0; i < 45; i++) field.StepSimulation(0.045f);
                Assert.IsTrue(field.IsSleeping, "Field must auto-sleep after idle decay.");
                Assert.AreEqual(0.0f, field.CurrentFade, 1e-5f);

                int blitsAfterSleep = field.TotalBlitDispatches;
                for (int i = 0; i < 10; i++) field.StepSimulation(0.045f);
                Assert.AreEqual(blitsAfterSleep, field.TotalBlitDispatches, "No blits allowed while asleep.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WaveField_CoalescesHighFpsSubFrameMovesIntoSingle30HzTick()
        {
            GameObject go = new GameObject("__TestHighFpsThrottle__");
            try
            {
                WoterDynamicWaveField field = go.AddComponent<WoterDynamicWaveField>();
                field.Resolution = 64;

                // Simulate 4 frames at 120 FPS (33.3ms total): must coalesce and dispatch at most 1 GPU step (2 blits).
                for (int f = 0; f < 4; f++)
                {
                    field.QueueWakeSegment(new SweptWakeSegment
                    {
                        PrevUv = new Vector2(0.30f + f * 0.02f, 0.50f),
                        CurrUv = new Vector2(0.32f + f * 0.02f, 0.50f),
                        RadiusUv = 0.04f,
                        Strength = 0.25f,
                        BowBias = 1.25f
                    });
                    field.StepSimulation(0.0084f);
                }

                Assert.AreEqual(2, field.TotalBlitDispatches,
                    "4 frames at 120 FPS must coalesce into exactly 1 simulation step (2 blits) at 30 Hz.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
