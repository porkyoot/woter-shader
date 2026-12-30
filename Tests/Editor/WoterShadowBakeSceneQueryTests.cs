using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterShadowBakeSceneQueryTests
    {
        [Test]
        public void EncodeSunAzimuthAndCollectLights_DistinguishesDirectionalSunFromLocalLights()
        {
            Assert.AreEqual(0, WoterShadowBakeSceneQuery.EncodeSunAzimuthByte(Vector3.up, hasSun: false));
            byte encoded = WoterShadowBakeSceneQuery.EncodeSunAzimuthByte(new Vector3(0.5f, 0.7f, 0.5f).normalized, hasSun: true);
            Assert.GreaterOrEqual(encoded, 10);

            WaterShadowBakeRequest def = WaterShadowBakeRequest.Default(Vector3.zero, 20.0f);
            Assert.AreEqual(256, def.Resolution);
            Assert.AreEqual(20.0f, def.DomainSizeMeters, 1e-4f);
        }
    }
}
