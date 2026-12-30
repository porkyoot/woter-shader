using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Spawns a bounded 96x96 (30 Hz) WoterDynamicWaveField and an orbiting figure-8 WoterWaveInteractor buoy
    /// inside the showcase pool so users can immediately inspect connected bow waves, mesh-edge bounces,
    /// seabed caustic wakes, and indoor ceiling projector wakes in Play Mode.
    /// </summary>
    public static class WoterDynamicWaveDemoBuilder
    {
        public const string WaveFieldObjectName = "DynamicWaveField";
        public const string WakeBuoyObjectName = "DynamicWakeBuoy";

        public static WoterDynamicWaveField SpawnShowcaseWaveSystem(
            Transform parent,
            float waterLevelY,
            bool persistAssets)
        {
            GameObject fieldGo = new GameObject(WaveFieldObjectName);
            fieldGo.transform.SetParent(parent, false);
            fieldGo.transform.localPosition = new Vector3(0.0f, waterLevelY, 9.5f);

            WoterDynamicWaveField field = fieldGo.AddComponent<WoterDynamicWaveField>();
            field.Resolution = 96;
            field.DomainSizeXz = new Vector2(14.0f, 14.0f);
            field.WaveParams = DynamicWaveParams.Default;
            fieldGo.AddComponent<WoterAvatarWakeTracker>();

            WoterRealtimeSunShadowMap sunShadow = fieldGo.AddComponent<WoterRealtimeSunShadowMap>();
            sunShadow.DomainHalfExtent = 16.0f;

            Material buoyMat = WoterProjectorPrefabBuilder.GetOrCreateShowcaseMaterial(
                WoterDemoScenePopulator.ShowcaseMatFolder,
                "WoterWakeBuoyOrange.mat",
                new Color(0.98f, 0.42f, 0.14f, 1.0f),
                persistAssets);

            GameObject buoy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            buoy.name = WakeBuoyObjectName;
            buoy.transform.SetParent(fieldGo.transform, false);
            buoy.transform.localScale = new Vector3(0.65f, 0.48f, 0.65f);
            Collider col = buoy.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            MeshRenderer renderer = buoy.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = buoyMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            WoterWaveInteractor interactor = buoy.AddComponent<WoterWaveInteractor>();
            interactor.HullRadiusMeters = 0.45f;
            interactor.WakeStrength = 0.24f;
            interactor.BowWaveBias = 1.35f;
            interactor.ConfigureDemoOrbit(
                new Vector3(0.0f, waterLevelY, 9.5f),
                radiusX: 3.4f,
                radiusZ: 2.6f,
                angularSpeed: 0.95f);

            return field;
        }
    }
}
