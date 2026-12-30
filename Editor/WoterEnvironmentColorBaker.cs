using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Automatically samples the active Unity scene's Skybox, Reflection Probes, Ambient Lighting,
    /// and Directional Sun to bake harmonized water colors onto WaterSurface and its linked companions by default.
    /// </summary>
    public static class WoterEnvironmentColorBaker
    {
        public const string AutoEnvColorsProp = "_AutoEnvironmentColors";
        private const string HashSessionPrefix = "WoterShoder.EnvColorHash.";

        public static bool IsAutoBakeEnabled(Material surfaceMat)
        {
            return surfaceMat != null
                && surfaceMat.HasProperty(AutoEnvColorsProp)
                && surfaceMat.GetFloat(AutoEnvColorsProp) >= 0.5f;
        }

        public static bool AutoRefreshIfEnvironmentChanged(Material surfaceMat)
        {
            if (!WoterCompanionMaterialLocator.IsSurfaceWaterMaterial(surfaceMat) || !IsAutoBakeEnabled(surfaceMat))
            {
                return false;
            }

            int currentHash = ComputeSceneEnvironmentHash();
            string key = HashSessionPrefix + surfaceMat.GetInstanceID();
            if (SessionState.GetInt(key, 0) == currentHash) return false;

            SessionState.SetInt(key, currentHash);
            BakeFromActiveScene(surfaceMat, recordUndo: false);
            return true;
        }

        public static BakedWaterColorPalette BakeFromActiveScene(Material surfaceMat, bool recordUndo)
        {
            EnvironmentColorSample sample = SampleActiveSceneEnvironment();
            float shallowA = surfaceMat != null && surfaceMat.HasProperty("_DownColor")
                ? surfaceMat.GetColor("_DownColor").a
                : 0.20f;
            float deepA = surfaceMat != null && surfaceMat.HasProperty("_OutColor")
                ? surfaceMat.GetColor("_OutColor").a
                : 0.90f;

            BakedWaterColorPalette pal = EnvironmentWaterPaletteMath.ComputePalette(sample, shallowA, deepA);
            if (surfaceMat == null) return pal;

            if (recordUndo) Undo.RecordObject(surfaceMat, "Auto-Bake Water Colors from Scene Environment");
            surfaceMat.SetColor("_HorizonSkyColor", pal.HorizonSkyColor);
            surfaceMat.SetColor("_ZenithSkyColor", pal.ZenithSkyColor);
            surfaceMat.SetColor("_DownColor", pal.ShallowDownColor);
            surfaceMat.SetColor("_OutColor", pal.DeepOutColor);
            surfaceMat.SetColor("_CrestScatterColor", pal.WavePeakGlowColor);
            EditorUtility.SetDirty(surfaceMat);

            if (WoterMaterialSyncService.IsSyncLocked(surfaceMat))
            {
                List<Material> deps = WoterCompanionMaterialLocator.ResolveAllDependentMaterials(surfaceMat);
                for (int i = 0; i < deps.Count; i++) ApplyCompanionPalette(deps[i], pal, recordUndo);
            }

            SessionState.SetInt(HashSessionPrefix + surfaceMat.GetInstanceID(), ComputeSceneEnvironmentHash());
            return pal;
        }

        public static EnvironmentColorSample SampleActiveSceneEnvironment()
        {
            Color skyHor;
            Color skyZen;
            if (RenderSettings.skybox != null)
            {
                skyHor = RenderDirectionalSkySample(new Vector3(0.32f, 0.09f, 0.94f));
                skyZen = RenderDirectionalSkySample(new Vector3(0.0f, 0.96f, 0.28f));
            }
            else
            {
                SphericalHarmonicsL2 sh = RenderSettings.ambientProbe;
                Color[] shResults = new Color[2];
                Vector3[] dirs = { new Vector3(0.0f, 0.08f, 1.0f).normalized, Vector3.up };
                sh.Evaluate(dirs, shResults);
                skyHor = Color.Lerp(shResults[0], RenderSettings.ambientEquatorColor, 0.35f);
                skyZen = Color.Lerp(shResults[1], RenderSettings.ambientSkyColor, 0.35f);
            }

            BlendSceneReflectionProbeInfluence(ref skyHor, ref skyZen);

            Light sun = ResolveSceneDirectionalSun();
            Color sunCol = sun != null
                ? sun.color * Mathf.Clamp(sun.intensity, 0.05f, 1.6f)
                : Color.Lerp(skyHor, Color.white, 0.45f);
            float sunElev = sun != null
                ? Mathf.InverseLerp(-0.12f, 0.55f, -sun.transform.forward.y)
                : Mathf.Clamp01(EnvironmentWaterPaletteMath.ComputeLuminance(skyZen) * 1.4f);

            return new EnvironmentColorSample
            {
                SkyHorizon = skyHor,
                SkyZenith = skyZen,
                SunColor = sunCol,
                SunElevation01 = sunElev
            };
        }

        public static int ComputeSceneEnvironmentHash()
        {
            unchecked
            {
                int h = HashSkyboxAndSun(RenderSettings.skybox, ResolveSceneDirectionalSun());
                h = h * 31 + RenderSettings.ambientSkyColor.GetHashCode();
                h = h * 31 + Mathf.RoundToInt(RenderSettings.ambientIntensity * 100.0f);

                ReflectionProbe[] probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
                h = h * 31 + probes.Length;
                for (int i = 0; i < probes.Length; i++)
                {
                    ReflectionProbe p = probes[i];
                    if (p == null || !p.isActiveAndEnabled) continue;
                    h = h * 31 + Mathf.RoundToInt(p.intensity * 100.0f);
                    h = h * 31 + p.backgroundColor.GetHashCode();
                }

                return h;
            }
        }

        private static int HashSkyboxAndSun(Material sky, Light sun)
        {
            unchecked
            {
                int h = 17;
                if (sky != null)
                {
                    h = h * 31 + sky.GetInstanceID();
                    if (sky.HasProperty("_SkyTint")) h = h * 31 + sky.GetColor("_SkyTint").GetHashCode();
                    if (sky.HasProperty("_Tint")) h = h * 31 + sky.GetColor("_Tint").GetHashCode();
                    if (sky.HasProperty("_Exposure")) h = h * 31 + Mathf.RoundToInt(sky.GetFloat("_Exposure") * 1000.0f);
                }

                if (sun != null)
                {
                    h = h * 31 + sun.color.GetHashCode();
                    h = h * 31 + Mathf.RoundToInt(sun.intensity * 100.0f);
                    h = h * 31 + Mathf.RoundToInt(sun.transform.forward.y * 1000.0f);
                }

                return h;
            }
        }

        private static void ApplyCompanionPalette(Material dep, BakedWaterColorPalette pal, bool recordUndo)
        {
            if (dep == null || !WoterMaterialSyncService.IsSyncLocked(dep)) return;
            if (recordUndo) Undo.RecordObject(dep, "Auto-Bake Companion Water Colors");
            if (dep.HasProperty("_AbsorptionTint")) dep.SetColor("_AbsorptionTint", pal.UnderwaterFilterTint);
            if (dep.HasProperty("_DeepFogColor")) dep.SetColor("_DeepFogColor", pal.UnderwaterDeepFogColor);
            if (dep.HasProperty("_CausticColor")) dep.SetColor("_CausticColor", pal.ProjectedBounceTint);
            EditorUtility.SetDirty(dep);
        }

        private static Color RenderDirectionalSkySample(Vector3 lookDirection)
        {
            RenderTexture rt = RenderTexture.GetTemporary(8, 8, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D readback = new Texture2D(8, 8, TextureFormat.RGBA32, mipChain: false, linear: false);
            GameObject camGo = new GameObject("__WoterEnvSkySampler__") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                Camera cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.cullingMask = 0;
                cam.fieldOfView = 26.0f;
                cam.transform.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                readback.ReadPixels(new Rect(0, 0, 8, 8), 0, 0, false);
                Color32[] pixels = readback.GetPixels32();
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < pixels.Length; i++)
                {
                    sum += new Vector3(pixels[i].r, pixels[i].g, pixels[i].b) * (1.0f / 255.0f);
                }

                Vector3 avg = sum / Mathf.Max(pixels.Length, 1);
                return new Color(avg.x, avg.y, avg.z, 1.0f);
            }
            finally
            {
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(readback);
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void BlendSceneReflectionProbeInfluence(ref Color skyHor, ref Color skyZen)
        {
            ReflectionProbe[] probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            for (int i = 0; i < probes.Length; i++)
            {
                ReflectionProbe p = probes[i];
                if (p == null || !p.isActiveAndEnabled) continue;
                float probeGain = Mathf.Clamp(p.intensity, 0.25f, 1.75f);
                skyHor *= Mathf.Lerp(1.0f, probeGain, 0.30f);
                skyZen *= Mathf.Lerp(1.0f, probeGain, 0.30f);
                if (p.clearFlags == ReflectionProbeClearFlags.SolidColor)
                {
                    skyHor = Color.Lerp(skyHor, p.backgroundColor * probeGain, 0.35f);
                    skyZen = Color.Lerp(skyZen, p.backgroundColor * probeGain, 0.35f);
                }

                break;
            }
        }

        private static Light ResolveSceneDirectionalSun()
        {
            if (RenderSettings.sun != null && RenderSettings.sun.isActiveAndEnabled) return RenderSettings.sun;
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            Light best = null;
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || !l.isActiveAndEnabled || l.type != LightType.Directional) continue;
                if (best == null || l.intensity > best.intensity) best = l;
            }

            return best;
        }
    }
}
