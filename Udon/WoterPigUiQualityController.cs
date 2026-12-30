using Is.Pig.Ui;
using UdonSharp;
using UnityEngine;

namespace Is.Pig.WoterShoder.Udon
{
    /// <summary>
    /// VRChat UdonSharp PiGUI master performance slider + 40 FPS target dynamic auto-scaler.
    /// Runs locally per player (BehaviourSyncMode.None) so low-end PCs automatically scale down
    /// without affecting high-end friends. Easy to reskin or swap any PiGUI control prefab.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class WoterPigUiQualityController : UdonSharpBehaviour
    {
        [Header("PiGUI Master Controls")]
        [SerializeField] private PigUiSlider performanceSlider;
        [SerializeField] private PigUiSwitch autoFpsSwitch;
        [SerializeField] private PigUiLedLabel statusLedLabel;
        [SerializeField] private WoterPigUiFineControls fineControls;

        [Header("40 FPS Dynamic Auto-Scaler")]
        [SerializeField, Range(0, 4)] private int defaultTier = 3;
        [SerializeField] private float targetMinFps = 40.0f;
        [SerializeField] private float upgradeHysteresisFps = 52.0f;
        [SerializeField] private float warmupSeconds = 3.0f;
        [SerializeField] private float downgradeHoldSeconds = 2.5f;
        [SerializeField] private float upgradeHoldSeconds = 8.0f;
        [SerializeField, Range(0, 4)] private int maxAutoTier = 3;

        private int _activeTier;
        private bool _autoEnabled;
        private bool _isCustom;
        private float _elapsed;
        private float _smoothedFps = 60.0f;
        private float _lowHold;
        private float _highHold;
        private float _ledRefreshTimer;

        private void Start()
        {
            _activeTier = Mathf.Clamp(defaultTier, 0, 4);
            _autoEnabled = true;
            _isCustom = false;
            if (autoFpsSwitch != null) autoFpsSwitch.SetOnWithoutNotify(true, false);
            ApplyTier(_activeTier, false);
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0005f, 0.25f);
            float instant = 1.0f / dt;
            float alpha = 1.0f - Mathf.Exp(-dt * 4.5f);
            _smoothedFps = _elapsed <= 0.001f ? instant : Mathf.Lerp(_smoothedFps, instant, alpha);
            _elapsed += dt;

            _ledRefreshTimer += dt;
            if (_ledRefreshTimer >= 0.50f)
            {
                _ledRefreshTimer = 0.0f;
                RefreshStatusLed();
            }

            if (!_autoEnabled || _elapsed < warmupSeconds) return;
            EvaluateAdaptiveTierStep(dt);
        }

        public void OnPerformanceSliderChanged()
        {
            if (performanceSlider == null) return;
            int tier = Mathf.Clamp(Mathf.RoundToInt(performanceSlider.Value * 4.0f), 0, 4);
            ApplyTier(tier, true);
        }

        public void OnAutoFpsToggled()
        {
            if (autoFpsSwitch == null) return;
            _autoEnabled = autoFpsSwitch.IsOn;
            _lowHold = 0.0f;
            _highHold = 0.0f;
            if (_autoEnabled && _isCustom)
            {
                ApplyTier(_activeTier, false);
                return;
            }

            RefreshStatusLed();
        }

        public void OnResetPressed()
        {
            _autoEnabled = true;
            _isCustom = false;
            _lowHold = 0.0f;
            _highHold = 0.0f;
            if (autoFpsSwitch != null) autoFpsSwitch.SetOnWithoutNotify(true, false);
            ApplyTier(Mathf.Clamp(defaultTier, 0, 4), false);
        }

        public void MarkCustomProfile()
        {
            _isCustom = true;
            _autoEnabled = false;
            if (autoFpsSwitch != null) autoFpsSwitch.SetOnWithoutNotify(false, false);
            RefreshStatusLed();
        }

        public void ApplyTier(int tier, bool pauseAuto)
        {
            _activeTier = Mathf.Clamp(tier, 0, 4);
            _isCustom = false;
            if (pauseAuto)
            {
                _autoEnabled = false;
                if (autoFpsSwitch != null) autoFpsSwitch.SetOnWithoutNotify(false, false);
            }

            if (performanceSlider != null)
            {
                performanceSlider.SetValueWithoutNotify(_activeTier * 0.25f);
            }

            if (fineControls != null) fineControls.SyncFromTier(_activeTier);
            RefreshStatusLed();
        }

        private void EvaluateAdaptiveTierStep(float dt)
        {
            if (_smoothedFps < targetMinFps)
            {
                _highHold = 0.0f;
                _lowHold += dt;
                if (_lowHold >= downgradeHoldSeconds && _activeTier > 0)
                {
                    _lowHold = 0.0f;
                    ApplyTier(_activeTier - 1, false);
                }

                return;
            }

            _lowHold = 0.0f;
            if (_smoothedFps < upgradeHysteresisFps || _activeTier >= maxAutoTier)
            {
                _highHold = 0.0f;
                return;
            }

            _highHold += dt;
            if (_highHold >= upgradeHoldSeconds)
            {
                _highHold = 0.0f;
                ApplyTier(_activeTier + 1, false);
            }
        }

        private void RefreshStatusLed()
        {
            if (statusLedLabel == null) return;
            string name = ResolveTierName();
            int fpsInt = Mathf.RoundToInt(_smoothedFps);
            string mode = _autoEnabled ? "AUTO" : "MANUAL";
            statusLedLabel.SetText("WATER: " + name + " | " + fpsInt.ToString() + " FPS | " + mode);
        }

        private string ResolveTierName()
        {
            if (_isCustom) return "CUSTOM";
            if (_activeTier == 0) return "POTATO";
            if (_activeTier == 1) return "LOW";
            if (_activeTier == 2) return "MEDIUM";
            if (_activeTier == 4) return "ULTRA";
            return "HIGH";
        }
    }
}
