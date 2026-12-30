using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Standard Unity runtime driver for WoterShoder performance profiles, fine custom overrides,
    /// and the 40 FPS target dynamic auto-scaler (mirrors Udon/WoterPigUiQualityController for non-VRChat Play Mode & tests).
    /// </summary>
    public sealed class WoterAdaptiveQualityController : MonoBehaviour
    {
        [Header("Water Targets")]
        [SerializeField] private Material _surfaceMaterial;
        [SerializeField] private Material _causticFloorMaterial;
        [SerializeField] private Material _projectorMaterial;
        [SerializeField] private GameObject _projectorObject;
        [SerializeField] private WoterDynamicWaveField _dynamicWaveField;
        [SerializeField] private WoterRealtimeSunShadowMap _realtimeShadowMap;

        [Header("Performance Profile & 40 FPS Auto-Scaler")]
        [SerializeField] private WaterQualityTier _defaultTier = WaterQualityTier.High;
        [SerializeField] private AdaptiveFpsConfig _fpsConfig = AdaptiveFpsConfig.Default40Fps;

        private AdaptiveFpsState _fpsState = AdaptiveFpsState.Create(WaterQualityTier.High, autoEnabled: true);
        private WaterQualitySettings _activeSettings;

        public WaterQualitySettings ActiveSettings => _activeSettings;
        public AdaptiveFpsState FpsState => _fpsState;
        public bool IsAutoFpsEnabled => _fpsState.AutoEnabled;

        public void ConfigureTargets(
            Material surfaceMat,
            Material floorMat,
            Material projectorMat,
            GameObject projectorGo)
        {
            _surfaceMaterial = surfaceMat;
            _causticFloorMaterial = floorMat;
            _projectorMaterial = projectorMat;
            _projectorObject = projectorGo;
        }

        private void OnEnable()
        {
            _fpsState = AdaptiveFpsState.Create(_defaultTier, autoEnabled: true);
            ApplyPresetTier(_defaultTier, pauseAuto: false);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            TickAdaptiveFps(Time.unscaledDeltaTime);
        }

        public bool TickAdaptiveFps(float deltaTime)
        {
            if (!WaterPerformanceProfileMath.StepAdaptiveFps(ref _fpsState, deltaTime, _fpsConfig))
            {
                return false;
            }

            ApplyPresetTier(_fpsState.ActiveTier, pauseAuto: false);
            return true;
        }

        public void ApplyPerformanceSlider(float normalizedSlider)
        {
            WaterQualityTier tier = WaterPerformanceProfileMath.SliderToTier(normalizedSlider);
            ApplyPresetTier(tier, pauseAuto: true);
        }

        public void ApplyPresetTier(WaterQualityTier tier, bool pauseAuto)
        {
            _fpsState.ActiveTier = tier;
            if (pauseAuto) _fpsState.AutoEnabled = false;
            _activeSettings = WaterPerformanceProfileMath.BuildPreset(tier);
            PushSettingsToTargets(_activeSettings);
        }

        public void ApplyCustomSettings(WaterQualitySettings custom)
        {
            custom.IsCustom = true;
            _fpsState.AutoEnabled = false;
            _activeSettings = custom;
            PushSettingsToTargets(_activeSettings);
        }

        public void SetAutoFpsEnabled(bool enabled)
        {
            _fpsState.AutoEnabled = enabled;
            if (enabled) ApplyPresetTier(_fpsState.ActiveTier, pauseAuto: false);
        }

        private void PushSettingsToTargets(WaterQualitySettings s)
        {
            ApplyMaterialValues(_surfaceMaterial, s);
            ApplyMaterialValues(_causticFloorMaterial, s);
            ApplyMaterialValues(_projectorMaterial, s);

            if (_projectorObject != null) _projectorObject.SetActive(s.WallProjectorEnabled);
            if (_dynamicWaveField != null) _dynamicWaveField.enabled = s.DynamicWaves;
            if (_realtimeShadowMap != null) _realtimeShadowMap.enabled = s.ShadowsEnabled;
        }

        private static void ApplyMaterialValues(Material mat, WaterQualitySettings s)
        {
            if (mat == null) return;
            if (mat.HasProperty("_WaveSpeed")) mat.SetFloat("_WaveSpeed", s.WaveAnimation ? s.WaveSpeed : 0.0f);
            if (mat.HasProperty("_RippleStrength")) mat.SetFloat("_RippleStrength", s.RippleStrength);
            if (mat.HasProperty("_ReflectionIntensity")) mat.SetFloat("_ReflectionIntensity", s.ReflectionIntensity);
            if (mat.HasProperty("_ShadowStrength")) mat.SetFloat("_ShadowStrength", s.ShadowsEnabled ? s.ShadowStrength : 0.0f);
            if (mat.HasProperty("_DynamicWaveStrength")) mat.SetFloat("_DynamicWaveStrength", s.DynamicWaves ? s.DynamicWaveStrength : 0.0f);
            if (mat.HasProperty("_WaterIOR")) mat.SetFloat("_WaterIOR", s.WaterIor);
            if (mat.HasProperty("_Viscosity")) mat.SetFloat("_Viscosity", s.Viscosity);
        }
    }
}
