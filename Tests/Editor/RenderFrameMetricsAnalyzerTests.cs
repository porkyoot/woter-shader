using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class RenderFrameMetricsAnalyzerTests
    {
        [Test]
        public void Analyze_DistinguishesBrightCenterWindowFromDarkRim()
        {
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                Color32[] px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (y / (float)size) * 2.0f - 1.0f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x / (float)size) * 2.0f - 1.0f;
                        bool isCenter = (nx * nx + ny * ny) < 0.25f;
                        px[y * size + x] = isCenter
                            ? new Color32(180, 220, 255, 255)
                            : new Color32(15, 40, 70, 255);
                    }
                }

                tex.SetPixels32(px);
                tex.Apply();
                RenderViewMetric metric = RenderFrameMetricsAnalyzer.Analyze("snell_synthetic", "/tmp/test.png", tex);

                Assert.Greater(metric.CenterLuminance, metric.RimLuminance * 3.0f);
                Assert.Greater(metric.BlueToRedRatio, 1.2f);
                Assert.Greater(metric.LuminanceStdDev, 0.1f);
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }
    }
}
