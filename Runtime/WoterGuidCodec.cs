using System.Text;
using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Exact 128-bit IEEE-754 float32 pair storing eight 16-bit hex chunks of a Unity AssetDatabase GUID
    /// directly inside two Material Vector4 properties without precision loss.
    /// </summary>
    public readonly struct EncodedGuidVectors
    {
        public Vector4 Low { get; }
        public Vector4 High { get; }

        public EncodedGuidVectors(Vector4 low, Vector4 high)
        {
            Low = low;
            High = high;
        }
    }

    /// <summary>
    /// Pure deterministic codec converting 32-character hex Unity Asset GUIDs to and from two Vector4 values.
    /// Every ushort [0..65535] is bit-exact in float32's 24-bit mantissa.
    /// </summary>
    public static class WoterGuidCodec
    {
        public static EncodedGuidVectors Encode(string assetGuid)
        {
            if (string.IsNullOrEmpty(assetGuid) || assetGuid.Length != 32)
            {
                return new EncodedGuidVectors(Vector4.zero, Vector4.zero);
            }

            ushort[] chunks = new ushort[8];
            for (int c = 0; c < 8; c++)
            {
                if (!TryParseHexChunk16(assetGuid, c * 4, out chunks[c]))
                {
                    return new EncodedGuidVectors(Vector4.zero, Vector4.zero);
                }
            }

            Vector4 low = new Vector4(chunks[0], chunks[1], chunks[2], chunks[3]);
            Vector4 high = new Vector4(chunks[4], chunks[5], chunks[6], chunks[7]);
            return new EncodedGuidVectors(low, high);
        }

        public static string Decode(Vector4 low, Vector4 high)
        {
            float[] raw = { low.x, low.y, low.z, low.w, high.x, high.y, high.z, high.w };
            bool anyNonZero = false;
            StringBuilder sb = new StringBuilder(32);

            for (int i = 0; i < 8; i++)
            {
                int rounded = Mathf.RoundToInt(raw[i]);
                if (rounded < 0 || rounded > 65535)
                {
                    return string.Empty;
                }

                if (rounded != 0)
                {
                    anyNonZero = true;
                }

                sb.Append(rounded.ToString("x4"));
            }

            return anyNonZero ? sb.ToString() : string.Empty;
        }

        private static bool TryParseHexChunk16(string hex, int startIndex, out ushort value)
        {
            int acc = 0;
            for (int i = 0; i < 4; i++)
            {
                int nibble = ParseHexNibble(hex[startIndex + i]);
                if (nibble < 0)
                {
                    value = 0;
                    return false;
                }

                acc = (acc << 4) | nibble;
            }

            value = (ushort)acc;
            return true;
        }

        private static int ParseHexNibble(char ch)
        {
            if (ch >= '0' && ch <= '9') return ch - '0';
            if (ch >= 'a' && ch <= 'f') return ch - 'a' + 10;
            if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
            return -1;
        }
    }
}
