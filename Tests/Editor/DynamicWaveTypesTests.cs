using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class DynamicWaveTypesTests
    {
        [Test]
        public void DynamicWaveParams_ClampedEnforcesCflStabilityAndSleepBounds()
        {
            DynamicWaveParams extreme = new DynamicWaveParams
            {
                PropagationSpeedSq = 2.0f,
                Damping = 1.5f,
                EdgeBounce = -0.4f,
                CausticFocusScale = 99.0f,
                AutoSleepSeconds = 0.1f,
                ArtificialFadeSeconds = 10.0f
            }.Clamped();

            Assert.LessOrEqual(extreme.PropagationSpeedSq, 0.42f);
            Assert.LessOrEqual(extreme.Damping, 0.997f);
            Assert.AreEqual(0.0f, extreme.EdgeBounce, 1e-5f);
            Assert.AreEqual(0.5f, extreme.AutoSleepSeconds, 1e-5f);
            Assert.AreEqual(0.5f, extreme.ArtificialFadeSeconds, 1e-5f);
        }

        [Test]
        public void SweptWakeSegment_PacksShaderVectorsCleanly()
        {
            SweptWakeSegment seg = new SweptWakeSegment
            {
                PrevUv = new Vector2(0.1f, 0.2f),
                CurrUv = new Vector2(0.4f, 0.8f),
                RadiusUv = 0.001f,
                Strength = 5.0f,
                BowBias = -1.0f
            };

            Assert.AreEqual(new Vector4(0.1f, 0.2f, 0.4f, 0.8f), seg.ToSegmentVector());
            Vector4 prm = seg.ToParamVector();
            Assert.AreEqual(0.005f, prm.x, 1e-5f);
            Assert.AreEqual(2.0f, prm.y, 1e-5f);
            Assert.AreEqual(0.0f, prm.z, 1e-5f);
        }
    }
}
