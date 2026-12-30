using System.IO;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Captures calibrated offscreen RGB frames and writes 2x2 verification contact sheets
    /// for dynamic water displacement visual parity tests.
    /// </summary>
    public static class WoterDynamicFrameCapturer
    {
        public static Color[] CaptureFrame(Vector3 camPos, Vector3 lookTarget, int tileSize)
        {
            GameObject camGo = new GameObject("__DynCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = camPos;
            cam.transform.LookAt(lookTarget, Vector3.up);
            cam.fieldOfView = 55.0f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 120.0f;
            cam.depthTextureMode = DepthTextureMode.Depth;

            RenderTexture rt = new RenderTexture(tileSize, tileSize, 24, RenderTextureFormat.ARGB32);
            Texture2D tex = new Texture2D(tileSize, tileSize, TextureFormat.RGBA32, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, tileSize, tileSize), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                return tex.GetPixels();
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        public static float ComputeMeanRgbDelta(Color[] a, Color[] b)
        {
            double sum = 0.0;
            for (int i = 0; i < a.Length; i++)
            {
                sum += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
            }

            return (float)(sum / (a.Length * 3.0));
        }

        public static void WriteContactSheet2x2(Color[][] tiles, int tileSize, string path)
        {
            Texture2D sheet = new Texture2D(tileSize * 2, tileSize * 2, TextureFormat.RGBA32, false);
            try
            {
                sheet.SetPixels(0, tileSize, tileSize, tileSize, tiles[0]);
                sheet.SetPixels(tileSize, tileSize, tileSize, tileSize, tiles[1]);
                sheet.SetPixels(0, 0, tileSize, tileSize, tiles[2]);
                sheet.SetPixels(tileSize, 0, tileSize, tileSize, tiles[3]);
                sheet.Apply();
                File.WriteAllBytes(path, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }
    }
}
