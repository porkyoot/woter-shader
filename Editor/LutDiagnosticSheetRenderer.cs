using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Renders a 2x2 diagnostic contact sheet of the 4-channel Distortion LUT:
    /// Top-Left = reconstructed normal map (RG), Top-Right = wave height (B),
    /// Bottom-Left = decoded Snell caustics (A), Bottom-Right = 2x2 seamless tiling check.
    /// </summary>
    public static class LutDiagnosticSheetRenderer
    {
        public static byte[] RenderPng(Color32[] pixels, LutBakeSettings settings)
        {
            int n = settings.Resolution;
            int sheetSize = n * 2;
            Color32[] sheet = new Color32[sheetSize * sheetSize];

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    Color32 raw = pixels[y * n + x];
                    sheet[(y + n) * sheetSize + x] = VisualizeNormalPreview(raw, settings.MaxEncodedSlope);
                    sheet[(y + n) * sheetSize + (x + n)] = new Color32(raw.b, raw.b, raw.b, 255);
                    sheet[y * sheetSize + x] = VisualizeCausticPreview(raw.a, settings.MaxCausticIrradiance);
                    sheet[y * sheetSize + (x + n)] = VisualizeTiledSeamCheck(pixels, n, x, y);
                }
            }

            Texture2D tex = new Texture2D(sheetSize, sheetSize, TextureFormat.RGBA32, false, false);
            try
            {
                tex.SetPixels32(sheet);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        private static Color32 VisualizeNormalPreview(Color32 raw, float maxSlope)
        {
            float sx = SnellCausticIntegrator.DecodeSlopeByte(raw.r, maxSlope);
            float sz = SnellCausticIntegrator.DecodeSlopeByte(raw.g, maxSlope);
            Vector3 n = new Vector3(-sx * 2.0f, -sz * 2.0f, 1.0f).normalized;
            byte nr = (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255.0f), 0, 255);
            byte ng = (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255.0f), 0, 255);
            byte nb = (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255.0f), 0, 255);
            return new Color32(nr, ng, nb, 255);
        }

        private static Color32 VisualizeCausticPreview(byte rawA, float maxIrradiance)
        {
            float c = SnellCausticIntegrator.DecodeCausticByte(rawA, maxIrradiance);
            float mapped = 1.0f - Mathf.Exp(-c * 0.85f);
            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(mapped, 1.35f) * 230.0f), 0, 255);
            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(mapped, 0.95f) * 248.0f), 0, 255);
            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(mapped, 0.72f) * 255.0f), 0, 255);
            return new Color32(r, g, b, 255);
        }

        private static Color32 VisualizeTiledSeamCheck(Color32[] pixels, int n, int x, int y)
        {
            int wx = (x * 2) & (n - 1);
            int wy = (y * 2) & (n - 1);
            Color32 sample = pixels[wy * n + wx];
            float c = sample.a / 255.0f;
            byte r = (byte)Mathf.Clamp((int)(sample.r * 0.55f + c * 110.0f), 0, 255);
            byte g = (byte)Mathf.Clamp((int)(sample.g * 0.55f + c * 115.0f), 0, 255);
            byte b = (byte)Mathf.Clamp((int)(120 + sample.b * 0.45f), 0, 255);
            return new Color32(r, g, b, 255);
        }

        public static void Write2x2TileSheet(string sheetPath, int tileRes, System.Collections.Generic.IReadOnlyList<Texture2D> tiles)
        {
            if (tiles == null || tiles.Count < 4) return;
            Texture2D sheet = new Texture2D(tileRes * 2, tileRes * 2, TextureFormat.RGBA32, false, false);
            try
            {
                sheet.SetPixels(0, tileRes, tileRes, tileRes, tiles[0].GetPixels());
                sheet.SetPixels(tileRes, tileRes, tileRes, tileRes, tiles[1].GetPixels());
                sheet.SetPixels(0, 0, tileRes, tileRes, tiles[2].GetPixels());
                sheet.SetPixels(tileRes, 0, tileRes, tileRes, tiles[3].GetPixels());
                sheet.Apply();
                System.IO.File.WriteAllBytes(sheetPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }
    }
}
