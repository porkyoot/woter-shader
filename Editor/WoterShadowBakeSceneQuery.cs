using System.Collections.Generic;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    public struct WaterShadowBakeRequest
    {
        public Vector3 DomainCenter;
        public float DomainSizeMeters;
        public int Resolution;
        public int PenumbraSamples;
        public float SolarConeHalfAngleDeg;

        public static WaterShadowBakeRequest Default(Vector3 center, float sizeMeters)
        {
            return new WaterShadowBakeRequest
            {
                DomainCenter = center,
                DomainSizeMeters = Mathf.Max(sizeMeters, 4.0f),
                Resolution = 256,
                PenumbraSamples = 12,
                SolarConeHalfAngleDeg = 1.65f
            };
        }
    }

    /// <summary>
    /// Discovers directional sun lights (Realtime, Mixed, or pure Baked) and local Point/Spot lights
    /// in the active scene for WoterWaterShadowBaker.
    /// </summary>
    public static class WoterShadowBakeSceneQuery
    {
        public static Light FindBestDirectionalSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            Light best = null;
            float bestInt = -1.0f;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].isActiveAndEnabled && lights[i].type == LightType.Directional
                    && lights[i].intensity > bestInt)
                {
                    best = lights[i];
                    bestInt = lights[i].intensity;
                }
            }

            return best;
        }

        public static Light[] CollectLocalLights()
        {
            Light[] all = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            List<Light> list = new List<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].isActiveAndEnabled && all[i].type != LightType.Directional)
                {
                    list.Add(all[i]);
                }
            }

            return list.ToArray();
        }

        public static byte EncodeSunAzimuthByte(Vector3 toSunDir, bool hasSun)
        {
            if (!hasSun) return 0;
            float angle = Mathf.Atan2(toSunDir.z, toSunDir.x);
            if (angle < 0.0f) angle += Mathf.PI * 2.0f;
            float norm = 0.04f + (angle / (Mathf.PI * 2.0f)) * 0.96f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(norm * 255.0f), 10, 255);
        }
    }
}
