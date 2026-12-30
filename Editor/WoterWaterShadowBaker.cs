using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// High-fidelity GPU water-plane light & soft-penumbra shadow baker (works with Realtime, Mixed, and pure Baked lights).
    /// Bakes a single 256x256 RGBA32 map (R=soft sun shadow, G=sky/roof visibility, B=baked local lights, A=sun azimuth)
    /// for 1-tap 0.00 ms runtime shadow & baked-light evaluation on low-end PCs and Meta Quest.
    /// </summary>
    public static class WoterWaterShadowBaker
    {
        private static readonly int SunOrthoFarId = Shader.PropertyToID("_WoterSunOrthoFar");

        private static readonly Vector3[] SkyDomeDirections =
        {
            Vector3.down,
            new Vector3( 0.45f, -0.89f,  0.00f).normalized,
            new Vector3(-0.45f, -0.89f,  0.00f).normalized,
            new Vector3( 0.00f, -0.89f,  0.45f).normalized,
            new Vector3( 0.00f, -0.89f, -0.45f).normalized
        };

        public static Texture2D BakeInMemory(WaterShadowBakeRequest req, out Vector4 packedBounds)
        {
            int res = Mathf.Clamp(req.Resolution, 32, 512);
            float size = Mathf.Max(req.DomainSizeMeters, 4.0f);
            req.Resolution = res;
            req.DomainSizeMeters = size;
            packedBounds = WaterShadowMath.PackDomainBounds(
                new Vector2(req.DomainCenter.x, req.DomainCenter.z), new Vector2(size, size));

            Light sun = WoterShadowBakeSceneQuery.FindBestDirectionalSun();
            Vector3 sunFwd = sun != null ? sun.transform.forward : new Vector3(0.32f, -0.82f, 0.47f).normalized;
            byte azimByte = WoterShadowBakeSceneQuery.EncodeSunAzimuthByte(-sunFwd, sun != null);

            float[] sunAccum = new float[res * res];
            int samples = Mathf.Clamp(req.PenumbraSamples, 1, 32);
            for (int s = 0; s < samples; s++)
            {
                Vector3 dir = WaterShadowMath.ComputeJitteredSunForward(sunFwd, s, samples, req.SolarConeHalfAngleDeg);
                AccumulateDepthDirection(req, dir, 1.0f / samples, sunAccum);
            }

            float[] skyAccum = new float[res * res];
            for (int i = 0; i < SkyDomeDirections.Length; i++)
            {
                AccumulateDepthDirection(req, SkyDomeDirections[i], 1.0f / SkyDomeDirections.Length, skyAccum);
            }

            Color32[] pixels = ComposeFinalPixels(req, sunAccum, skyAccum, azimByte);
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "WoterBakedShadowMap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        public static Texture2D BakeToAssetAndAssign(
            Material surfaceMaterial,
            WaterShadowBakeRequest req,
            string assetPath)
        {
            if (surfaceMaterial == null) throw new ArgumentNullException(nameof(surfaceMaterial));
            Texture2D memTex = BakeInMemory(req, out Vector4 packedBounds);
            try
            {
                string dir = Path.GetDirectoryName(assetPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(assetPath, memTex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(memTex);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            Texture2D assetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            AssignBakedShadowMap(surfaceMaterial, assetTex, packedBounds, WoterShadowMode.Baked);
            return assetTex;
        }

        public static void AssignBakedShadowMap(
            Material material,
            Texture2D shadowMap,
            Vector4 packedBounds,
            WoterShadowMode mode)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Assign Woter Baked Shadow Map");
            if (material.HasProperty("_BakedShadowMap")) material.SetTexture("_BakedShadowMap", shadowMap);
            if (material.HasProperty("_BakedShadowBounds")) material.SetVector("_BakedShadowBounds", packedBounds);
            WoterShadowsAccordionSection.SetShadowMode(material, mode);
            WoterMaterialSyncService.PropagateIfLocked(material);
            EditorUtility.SetDirty(material);
        }

        private static void AccumulateDepthDirection(
            WaterShadowBakeRequest req, Vector3 rayFwd, float weight, float[] accum)
        {
            Shader depthShader = Shader.Find("Hidden/WoterShoder/SunShadowDepthCaster");
            if (depthShader == null) return;

            int res = req.Resolution;
            float halfSize = req.DomainSizeMeters * 0.5f;
            SunOrthoShadowFrame frame = WaterShadowMath.BuildSunShadowFrame(req.DomainCenter, halfSize * 1.15f, rayFwd);
            Shader.SetGlobalFloat(SunOrthoFarId, frame.FarClip);

            Color[] depthPx = RenderDepthPixels(frame, depthShader, res);
            float minX = req.DomainCenter.x - halfSize;
            float minZ = req.DomainCenter.z - halfSize;
            float step = req.DomainSizeMeters / res;

            for (int y = 0; y < res; y++)
            {
                float wz = minZ + (y + 0.5f) * step;
                for (int x = 0; x < res; x++)
                {
                    Vector3 wp = new Vector3(minX + (x + 0.5f) * step, req.DomainCenter.y, wz);
                    Vector3 sc = frame.WorldToShadowUvZ.MultiplyPoint3x4(wp);
                    int sx = Mathf.Clamp((int)(sc.x * res), 0, res - 1);
                    int sy = Mathf.Clamp((int)(sc.y * res), 0, res - 1);
                    if (depthPx[sy * res + sx].r >= sc.z - 0.005f) accum[y * res + x] += weight;
                }
            }
        }

        private static Color[] RenderDepthPixels(SunOrthoShadowFrame frame, Shader depthShader, int res)
        {
            RenderTexture rt = new RenderTexture(res, res, 16, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
            Texture2D cpu = new Texture2D(res, res, TextureFormat.RFloat, false, true);
            GameObject camGo = new GameObject("__WoterBakeShadowCam__") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                Camera cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = frame.OrthoHalfSize;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = frame.FarClip;
                cam.aspect = 1.0f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.white;
                cam.cullingMask = PlanarReflectionMath.ComputeFullMirrorLayerMask() & ~(1 << 2);
                cam.transform.SetPositionAndRotation(frame.CameraPosition, frame.CameraRotation);
                cam.targetTexture = rt;
                cam.RenderWithShader(depthShader, "RenderType");

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                cpu.ReadPixels(new Rect(0, 0, res, res), 0, 0);
                cpu.Apply();
                RenderTexture.active = prev;
                return cpu.GetPixels();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(cpu);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static Color32[] ComposeFinalPixels(
            WaterShadowBakeRequest req, float[] sunVis, float[] skyVis, byte azimByte)
        {
            int res = req.Resolution;
            Light[] localLights = WoterShadowBakeSceneQuery.CollectLocalLights();
            Color32[] px = new Color32[res * res];
            float halfSize = req.DomainSizeMeters * 0.5f;
            float minX = req.DomainCenter.x - halfSize;
            float minZ = req.DomainCenter.z - halfSize;
            float step = req.DomainSizeMeters / res;

            for (int y = 0; y < res; y++)
            {
                float wz = minZ + (y + 0.5f) * step;
                for (int x = 0; x < res; x++)
                {
                    int idx = y * res + x;
                    Vector3 wp = new Vector3(minX + (x + 0.5f) * step, req.DomainCenter.y, wz);
                    float lum = 0.0f;
                    for (int l = 0; l < localLights.Length; l++)
                    {
                        lum += WaterShadowMath.EvaluateLocalBakedLightLuminance(localLights[l], wp);
                    }

                    px[idx] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(sunVis[idx]) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(skyVis[idx]) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(lum * 0.5f) * 255.0f),
                        azimByte);
                }
            }

            return px;
        }
    }
}
