using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDynamicWaveGpuBuffersTests
    {
        [Test]
        public void EnsureAllocatedAndDispatchStep_ProducesUnifiedDynamicLutAndIncrementsBlitCount()
        {
            WoterDynamicWaveGpuBuffers buffers = new WoterDynamicWaveGpuBuffers();
            try
            {
                Assert.IsTrue(buffers.EnsureAllocated(64));
                Assert.IsNotNull(buffers.DynamicLutTexture);
                Assert.AreEqual(64, buffers.DynamicLutTexture.width);

                Vector4[] segs = new Vector4[WoterDynamicWaveField.MaxWakeSegments];
                Vector4[] prms = new Vector4[WoterDynamicWaveField.MaxWakeSegments];
                segs[0] = new Vector4(0.30f, 0.50f, 0.55f, 0.50f);
                prms[0] = new Vector4(0.05f, 0.45f, 1.25f, 1.0f);

                buffers.DispatchStep(new DynamicWaveStepInput
                {
                    Params = DynamicWaveParams.Default,
                    SlopeScale = 2.6f,
                    WakeCount = 1,
                    Segments = segs,
                    SegmentParams = prms
                });

                Assert.AreEqual(2, buffers.TotalBlitDispatches);
            }
            finally
            {
                buffers.Release();
                Assert.IsNull(buffers.DynamicLutTexture);
            }
        }
    }
}
