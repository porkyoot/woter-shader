using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPlanarMirrorSimulatorTests
    {
        [Test]
        public void RenderPlanarMirrorTexture_ClearsBackgroundToZeroAlphaInAvatarHybridMode()
        {
            GameObject camGo = new GameObject("__MirrorSimTestCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(0.0f, 1.5f, -3.0f);
            cam.transform.LookAt(Vector3.zero);
            RenderTexture refRt = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = refRt;

            RenderTexture mirrorRt = null;
            Texture2D readback = null;
            try
            {
                mirrorRt = WoterPlanarMirrorSimulator.RenderPlanarMirrorTexture(
                    cam, 0.0f, PlanarReflectionMath.ComputeAvatarOnlyLayerMask(), transparentAvatarClear: true);

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = mirrorRt;
                readback = new Texture2D(mirrorRt.width, mirrorRt.height, TextureFormat.RGBA32, false);
                readback.ReadPixels(new Rect(0, 0, mirrorRt.width, mirrorRt.height), 0, 0);
                readback.Apply();
                RenderTexture.active = prev;

                Color corner = readback.GetPixel(2, 2);
                Assert.AreEqual(0.0f, corner.a, 1e-4f, "Empty sky in avatar-only mirror RT must retain alpha = 0.");
            }
            finally
            {
                cam.targetTexture = null;
                if (readback != null) Object.DestroyImmediate(readback);
                if (mirrorRt != null)
                {
                    mirrorRt.Release();
                    Object.DestroyImmediate(mirrorRt);
                }

                refRt.Release();
                Object.DestroyImmediate(refRt);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
