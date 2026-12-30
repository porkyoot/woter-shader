using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class DynamicWaveSimulationCoreTests
    {
        [Test]
        public void SweptWakeSegment_ProducesConnectedTroughWithZeroMidSegmentGapAndPositiveBowCrest()
        {
            SweptWakeSegment seg = new SweptWakeSegment
            {
                PrevUv = new Vector2(0.20f, 0.50f),
                CurrUv = new Vector2(0.65f, 0.50f),
                RadiusUv = 0.045f,
                Strength = 0.50f,
                BowBias = 1.40f
            };

            float startImp = DynamicWaveSimulationCore.EvaluateSweptWakeImpulse(seg.PrevUv, seg);
            float midImp = DynamicWaveSimulationCore.EvaluateSweptWakeImpulse(new Vector2(0.425f, 0.50f), seg);
            float noseAhead = DynamicWaveSimulationCore.EvaluateSweptWakeImpulse(new Vector2(0.65f + 0.045f * 0.90f, 0.50f), seg);

            Assert.Less(startImp, -0.35f, "Tail of swept segment must displace smoothly.");
            Assert.Less(midImp, -0.35f, "Midpoint of fast swept segment must remain continuously connected (no rings).");
            Assert.Greater(noseAhead, 0.15f, "Leading bow wave ahead of moving nose must pile water upward.");
        }

        [Test]
        public void ReferenceGrid_NeumannEdgeBounceReflectsMoreEnergyThanAbsorbingEdge()
        {
            const int n = 32;
            ReferenceWaveGrid bounce = new ReferenceWaveGrid(n);
            ReferenceWaveGrid absorb = new ReferenceWaveGrid(n);

            int idx = (n / 2) * n + (n - 3);
            bounce.Curr[idx] = 1.0f;
            absorb.Curr[idx] = 1.0f;

            DynamicWaveParams bounceCfg = DynamicWaveParams.Default;
            bounceCfg.EdgeBounce = 1.0f;
            DynamicWaveParams absorbCfg = DynamicWaveParams.Default;
            absorbCfg.EdgeBounce = 0.0f;

            for (int step = 0; step < 14; step++)
            {
                DynamicWaveSimulationCore.StepReferenceGrid(bounce, bounceCfg);
                DynamicWaveSimulationCore.StepReferenceGrid(absorb, absorbCfg);
            }

            Assert.Greater(bounce.ComputeTotalAbsEnergy(), absorb.ComputeTotalAbsEnergy() * 1.15f,
                "EdgeBounce=1.0 should preserve reflected wave energy off the mesh boundary.");
        }

        [Test]
        public void ComputeArtificialFadeFactor_RampsSmoothlyAndReachesExactZeroAtSleep()
        {
            DynamicWaveParams cfg = DynamicWaveParams.Default;
            cfg.AutoSleepSeconds = 5.0f;
            cfg.ArtificialFadeSeconds = 2.0f;

            Assert.AreEqual(1.0f, DynamicWaveSimulationCore.ComputeArtificialFadeFactor(0.0f, cfg), 1e-5f);
            Assert.AreEqual(1.0f, DynamicWaveSimulationCore.ComputeArtificialFadeFactor(3.0f, cfg), 1e-5f);

            float mid = DynamicWaveSimulationCore.ComputeArtificialFadeFactor(4.0f, cfg);
            Assert.AreEqual(0.5f, mid, 1e-4f);
            Assert.AreEqual(0.0f, DynamicWaveSimulationCore.ComputeArtificialFadeFactor(5.0f, cfg), 1e-5f);
            Assert.AreEqual(0.0f, DynamicWaveSimulationCore.ComputeArtificialFadeFactor(9.0f, cfg), 1e-5f);
        }
    }
}
