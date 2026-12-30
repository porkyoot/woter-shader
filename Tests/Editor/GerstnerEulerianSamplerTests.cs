using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class GerstnerEulerianSamplerTests
    {
        [Test]
        public void SynthesizeEulerianGrid_AnalyticalSlopesAgreeWithFiniteDifferences()
        {
            LutBakeSettings cfg = new LutBakeSettings(
                new Vector2Int(128, 777),
                new Vector4(3.0f, 10.0f, 0.4f, 0.2f),
                new Vector3(0.24f, 0.45f, 0.45f),
                new Vector3(1.3333f, 0.20f, 4.0f));

            EulerianWaveGrid grid = GerstnerEulerianSampler.SynthesizeEulerianGrid(cfg);
            int n = grid.Size;
            float invTwoDx = n * 0.5f;
            double dotSum = 0.0;
            double normA = 0.0;
            double normB = 0.0;

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int xm = (x - 1 + n) & (n - 1);
                    int xp = (x + 1) & (n - 1);
                    float fdX = (grid.Height[y * n + xp] - grid.Height[y * n + xm]) * invTwoDx;
                    float anX = grid.SlopeX[y * n + x];
                    dotSum += fdX * anX;
                    normA += fdX * fdX;
                    normB += anX * anX;
                }
            }

            double cosineSim = dotSum / Mathf.Sqrt((float)(normA * normB));
            Assert.Greater(cosineSim, 0.985, "Analytical Eulerian slopes must match finite-difference height gradients.");
        }

        [Test]
        public void SynthesizeEulerianGrid_WrapsSeamlesslyAcrossPeriodicTileBorders()
        {
            LutBakeSettings cfg = LutBakeSettings.WithResolution(64, 1234);
            EulerianWaveGrid grid = GerstnerEulerianSampler.SynthesizeEulerianGrid(cfg);
            int n = grid.Size;

            float maxBorderStep = 0.0f;
            float maxInteriorStep = 0.0f;
            for (int y = 0; y < n; y++)
            {
                float seamDiff = Mathf.Abs(grid.Height[y * n + 0] - grid.Height[y * n + (n - 1)]);
                if (seamDiff > maxBorderStep) maxBorderStep = seamDiff;

                for (int x = 0; x < n - 1; x++)
                {
                    float step = Mathf.Abs(grid.Height[y * n + (x + 1)] - grid.Height[y * n + x]);
                    if (step > maxInteriorStep) maxInteriorStep = step;
                }
            }

            Assert.LessOrEqual(maxBorderStep, maxInteriorStep * 1.15f, "Tile boundary must wrap without a discontinuity seam.");
        }
    }
}
