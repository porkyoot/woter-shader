using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterGuidCodecTests
    {
        [Test]
        public void EncodeAndDecode_RoundtripsFull128BitUnityGuidsWithoutPrecisionLoss()
        {
            string[] samples =
            {
                "0123456789abcdef0123456789abcdef",
                "ffffffffffffffffffffffffffffffff",
                "00000000000000000000000000000001",
                "91A4F7C201014B5E8A11C0DEC0DE0007"
            };

            foreach (string guid in samples)
            {
                EncodedGuidVectors encoded = WoterGuidCodec.Encode(guid);
                string decoded = WoterGuidCodec.Decode(encoded.Low, encoded.High);
                Assert.AreEqual(guid.ToLowerInvariant(), decoded);
            }
        }

        [Test]
        public void EncodeAndDecode_RejectsMalformedOrZeroVectors()
        {
            Assert.AreEqual(string.Empty, WoterGuidCodec.Decode(Vector4.zero, Vector4.zero));

            EncodedGuidVectors shortGuid = WoterGuidCodec.Encode("1234");
            Assert.AreEqual(string.Empty, WoterGuidCodec.Decode(shortGuid.Low, shortGuid.High));

            EncodedGuidVectors nonHex = WoterGuidCodec.Encode("zzzz456789abcdef0123456789abcdef");
            Assert.AreEqual(string.Empty, WoterGuidCodec.Decode(nonHex.Low, nonHex.High));

            Assert.AreEqual(string.Empty, WoterGuidCodec.Decode(new Vector4(-1f, 0f, 0f, 0f), Vector4.zero));
            Assert.AreEqual(string.Empty, WoterGuidCodec.Decode(new Vector4(70000f, 0f, 0f, 0f), Vector4.zero));
        }
    }
}
