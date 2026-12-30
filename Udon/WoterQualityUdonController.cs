using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

namespace Is.Pig.WoterShoder.Udon
{
    /// <summary>
    /// Core VRChat UdonSharp water performance controller and 40 FPS target dynamic auto-scaler.
    /// Has ZERO dependency on is.pig.ui: works standalone, with standard Unity uGUI controls,
    /// or bridged via externalUiBridge to optional PiGUI (Udon/PigUi/WoterPigUiAdapter) or any custom UI.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class WoterQualityUdonController : UdonSharpBehaviour
    {
        [Header("Core Links (Optional UI Targets)")]
        [SerializeField] private WoterFineControlsUdon fineControls;
        [SerializeField] private UdonBehaviour externalUiBridge;
        [SerializeField] private Slider uguiPerformanceSlider;
        [SerializeField] private Toggle uguiAutoFpsToggle;
        [SerializeField] private Text uguiStatusText;

        [Header("40 FPS Dynamic Auto-Scaler")]
        [SerializeField, Range(0, 4)] private int defaultTier = 3;
        [SerializeField] private float targetMinFps = 40.0f;
        [SerializeField] private float upgradeHysteresisFps = 52.0f;
        [SerializeField] private float warmupSeconds = 3.0f;
        [SerializeField] private float downgradeHoldSeconds = 2.5f;
        [SerializeField] private float upgradeHoldSeconds = 8.0f;
        [SerializeField, Range(0, 4)] private int maxAutoTier = 3;

        [HideInInspector] public int activeTier;
        [HideInInspector] public bool autoEnabled;
        [HideInInspector] public bool isCustom;
        [HideInInspector] public string statusText = "WATER: HIGH | 60 FPS | AUTO";

        private float _elapsed;
        private float _smoothedFps = 60.0f;
        private float _lowHold;
        private float _highHold;
        private float _statusTimer;

        private void Start()
        {
            activeTier = Mathf.Clamp(defaultTier, 0, 4);
            autoEnabled = true;
            isCustom = false;
            ApplyTier(activeTier, false);
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0005f, 0.25f);
            float instant = 1.0f / dt;
            float alpha = 1.0f - Mathf.Exp(-dt * 4.5f);
            _smoothedFps = _elapsed <= 0.001f ? instant : Mathf.Lerp(_smoothedFps, instant, alpha);
            _elapsed += dt;

            _statusTimer += dt;
            if (_statusTimer >= 0.50f)
            {
                _statusTimer = 0.0f;
                RefreshStatusOutputs();
            }

            if (!autoEnabled || _elapsed < warmupSeconds) return;
            EvaluateAdaptiveTierStep(dt);
        }

        public void OnUguiMasterChanged()
        {
            if (uguiPerformanceSlider != null)
            {
                int sliderTier = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(uguiPerformanceSlider.value) * 4.0f), 0, 4);
                if (sliderTier != activeTier)
                {
                    SetPerformanceNormalized(uguiPerformanceSlider.value);
                    return;
                }
            }

            if (uguiAutoFpsToggle != null && uguiAutoFpsToggle.isOn != autoEnabled)
            {
                SetAutoFps(uguiAutoFpsToggle.isOn);
            }
        }

        public void OnResetPressed()
        {
            autoEnabled = true;
            isCustom = false;
            _lowHold = 0.0f;
            _highHold = 0.0f;
            ApplyTier(Mathf.Clamp(defaultTier, 0, 4), false);
        }

        public void SetPerformanceNormalized(float normalized)
        {
            int tier = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(normalized) * 4.0f), 0, 4);
            ApplyTier(tier, true);
        }

        public void SetAutoFps(bool enabled)
        {
            autoEnabled = enabled;
            _lowHold = 0.0f;
            _highHold = 0.0f;
            if (autoEnabled && isCustom)
            {
                ApplyTier(activeTier, false);
                return;
            }

            RefreshStatusOutputs();
        }

        public void MarkCustomProfile()
        {
            isCustom = true;
            autoEnabled = false;
            RefreshStatusOutputs();
        }

        public void ApplyTier(int tier, bool pauseAuto)
        {
            activeTier = Mathf.Clamp(tier, 0, 4);
            isCustom = false;
            if (pauseAuto) autoEnabled = false;

            if (fineControls != null) fineControls.SyncFromTier(activeTier);
            RefreshStatusOutputs();
        }

        private void EvaluateAdaptiveTierStep(float dt)
        {
            if (_smoothedFps < targetMinFps)
            {
                _highHold = 0.0f;
                _lowHold += dt;
                if (_lowHold >= downgradeHoldSeconds && activeTier > 0)
                {
                    _lowHold = 0.0f;
                    ApplyTier(activeTier - 1, false);
                }

                return;
            }

            _lowHold = 0.0f;
            if (_smoothedFps < upgradeHysteresisFps || activeTier >= maxAutoTier)
            {
                _highHold = 0.0f;
                return;
            }

            _highHold += dt;
            if (_highHold >= upgradeHoldSeconds)
            {
                _highHold = 0.0f;
                ApplyTier(activeTier + 1, false);
            }
        }

        private static readonly string[] TierLabels = { "POTATO", "LOW", "MEDIUM", "HIGH", "ULTRA" };

        private void RefreshStatusOutputs()
        {
            string label = isCustom ? "CUSTOM" : TierLabels[Mathf.Clamp(activeTier, 0, 4)];
            string mode = autoEnabled ? "AUTO" : "MANUAL";
            statusText = "WATER: " + label + " | " + Mathf.RoundToInt(_smoothedFps).ToString() + " FPS | " + mode;

            if (uguiStatusText != null) uguiStatusText.text = statusText;
            if (uguiPerformanceSlider != null) uguiPerformanceSlider.SetValueWithoutNotify(activeTier * 0.25f);
            if (uguiAutoFpsToggle != null) uguiAutoFpsToggle.SetIsOnWithoutNotify(autoEnabled);
            if (externalUiBridge != null) externalUiBridge.SendCustomEvent("OnExternalUiRefresh");
        }
    }
}
