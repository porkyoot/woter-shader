using System;
using System.Collections.Generic;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    [Serializable]
    public sealed class RenderViewMetric
    {
        public string ViewName;
        public string FilePath;
        public float MeanLuminance;
        public float LuminanceStdDev;
        public float BlueToRedRatio;
        public float CenterLuminance;
        public float RimLuminance;
    }

    [Serializable]
    public sealed class WoterRenderSuiteReport
    {
        public string OutputDirectory;
        public string LutDiagnosticSheetPath;
        public string ContactSheetPath;
        public List<RenderViewMetric> Views = new List<RenderViewMetric>();
    }

    /// <summary>
    /// Computes luminance, spatial contrast, radial center-vs-rim brightness (for Snell's Window),
    /// and chromaticity ratios on captured test renders.
    /// </summary>
    public static class RenderFrameMetricsAnalyzer
    {
        private struct MetricAccumulator
        {
            public double SumLum;
            public double SumLumSq;
            public double SumR;
            public double SumB;
            public double CenterSum;
            public int CenterCount;
            public double RimSum;
            public int RimCount;
        }

        public static RenderViewMetric Analyze(string viewName, string filePath, Texture2D frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));

            Color32[] px = frame.GetPixels32();
            MetricAccumulator acc = new MetricAccumulator { SumR = 1e-6 };
            int w = frame.width;
            int h = frame.height;

            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)h) * 2.0f - 1.0f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)w) * 2.0f - 1.0f;
                    AccumulatePixel(ref acc, px[y * w + x], nx * nx + ny * ny);
                }
            }

            float mean = (float)(acc.SumLum / px.Length);
            float variance = Mathf.Max(0.0f, (float)(acc.SumLumSq / px.Length) - mean * mean);
            return new RenderViewMetric
            {
                ViewName = viewName,
                FilePath = filePath,
                MeanLuminance = mean,
                LuminanceStdDev = Mathf.Sqrt(variance),
                BlueToRedRatio = (float)(acc.SumB / acc.SumR),
                CenterLuminance = acc.CenterCount > 0 ? (float)(acc.CenterSum / acc.CenterCount) : mean,
                RimLuminance = acc.RimCount > 0 ? (float)(acc.RimSum / acc.RimCount) : mean
            };
        }

        private static void AccumulatePixel(ref MetricAccumulator acc, Color32 c, float radiusSq)
        {
            float lum = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255.0f;
            acc.SumLum += lum;
            acc.SumLumSq += lum * lum;
            acc.SumR += c.r;
            acc.SumB += c.b;

            if (radiusSq < 0.12f)
            {
                acc.CenterSum += lum;
                acc.CenterCount++;
            }
            else if (radiusSq > 0.72f)
            {
                acc.RimSum += lum;
                acc.RimCount++;
            }
        }
    }
}
