using System;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Serializable GPU-fenced frame-time telemetry snapshot produced by WoterPerformanceBenchmarkHarness.
    /// </summary>
    [Serializable]
    public sealed class WoterTelemetryReport
    {
        public string PassLabel;
        public int Width;
        public int Height;
        public int MeasuredFrames;
        public float BaselineOpaqueMs;
        public float DepthPrepassDeltaMs;
        public float CausticFloorDeltaMs;
        public float WaterSurfaceDeltaMs;
        public float IndoorProjectorDepthDeltaMs;
        public float IndoorProjectorOverlayDeltaMs;
        public float DynamicWaveActiveDeltaMs;
        public float FullStackTotalMs;
        public float FullStackNoDepthTotalMs;

        public float ComputeTotalWoterOverheadMs()
        {
            return FullStackTotalMs - BaselineOpaqueMs;
        }
    }
}
