using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Simulates VRChat's Householder + oblique-clipped stereo planar reflection camera (_ReflectionTex0)
    /// and synchronous 6-face ReflectionProbe cubemap bakes for deterministic headless GPU verification.
    /// </summary>
    public static class WoterPlanarMirrorSimulator
    {
        public static void WithTempDirectory(string prefix, System.Action<string> action)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), prefix + Path.GetRandomFileName());
            Directory.CreateDirectory(tempDir);
            try
            {
                action(tempDir);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }

        public static RenderTexture RenderPlanarMirrorTexture(
            Camera referenceCam,
            float waterPlaneY,
            int cullingMask,
            bool transparentAvatarClear)
        {
            int width = referenceCam.targetTexture != null ? referenceCam.targetTexture.width : 256;
            int height = referenceCam.targetTexture != null ? referenceCam.targetTexture.height : 256;
            RenderTexture mirrorRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

            GameObject mirrorCamGo = new GameObject("__WoterSimMirrorCam__");
            Camera mirrorCam = mirrorCamGo.AddComponent<Camera>();
            mirrorCam.CopyFrom(referenceCam);
            mirrorCam.cullingMask = cullingMask & ~(1 << PlanarReflectionMath.WaterLayer);
            mirrorCam.clearFlags = transparentAvatarClear ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            mirrorCam.backgroundColor = Color.clear;

            Vector3 planePos = new Vector3(0.0f, waterPlaneY, 0.0f);
            Matrix4x4 reflMatrix = PlanarReflectionMath.CalculateReflectionMatrix(planePos, Vector3.up);
            mirrorCam.worldToCameraMatrix = referenceCam.worldToCameraMatrix * reflMatrix;

            Vector4 clipPlane = PlanarReflectionMath.CalculateCameraSpaceClipPlane(
                mirrorCam.worldToCameraMatrix, planePos, Vector3.up, 0.02f);
            mirrorCam.projectionMatrix = referenceCam.CalculateObliqueMatrix(clipPlane);
            mirrorCam.targetTexture = mirrorRt;

            bool prevInvert = GL.invertCulling;
            try
            {
                GL.invertCulling = !prevInvert;
                mirrorCam.Render();
            }
            finally
            {
                GL.invertCulling = prevInvert;
                mirrorCam.targetTexture = null;
                Object.DestroyImmediate(mirrorCamGo);
            }

            return mirrorRt;
        }

        public static Cubemap BakeSynchronousProbeCubemap(ReflectionProbe probe, int resolution)
        {
            Cubemap cubemap = new Cubemap(resolution, TextureFormat.RGBAHalf, true);
            GameObject camGo = new GameObject("__WoterProbeBakeCam__");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = probe.transform.position;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = probe.cullingMask;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 250.0f;

            try
            {
                cam.RenderToCubemap(cubemap);
                cubemap.Apply(updateMipmaps: true, makeNoLongerReadable: false);
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = cubemap;
                return cubemap;
            }
            finally
            {
                Object.DestroyImmediate(camGo);
            }
        }

        public static Texture2D CaptureCameraFrame(Camera cam, RenderTexture rt)
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        public static float ComputeMeanRgbDelta(Texture2D a, Texture2D b)
        {
            Color32[] pa = a.GetPixels32();
            Color32[] pb = b.GetPixels32();
            double sum = 0.0;
            for (int i = 0; i < pa.Length; i++)
            {
                sum += (Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b)) / (3.0 * 255.0);
            }

            return (float)(sum / pa.Length);
        }

        public static Material CreateStandardTestMaterial(Color color)
        {
            Material m = new Material(Shader.Find("Standard")) { color = color };
            if (color.a >= 0.99f) return m;

            m.SetFloat("_Mode", 3.0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }
    }
}
