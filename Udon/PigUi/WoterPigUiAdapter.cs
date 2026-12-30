using Is.Pig.Ui;
using UdonSharp;
using UnityEngine;

namespace Is.Pig.WoterShoder.Udon.PigUi
{
    /// <summary>
    /// Optional is.pig.ui adapter compiled ONLY when is.pig.ui is installed (WOTER_HAS_PIGUI).
    /// Bridges tactile PiGUI 3D sliders, switches, buttons, and LED status labels to the
    /// PiGUI-independent core WoterQualityUdonController and WoterFineControlsUdon scripts.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class WoterPigUiAdapter : UdonSharpBehaviour
    {
        [Header("Core PiGUI-Independent Controllers")]
        [SerializeField] private WoterQualityUdonController qualityController;
        [SerializeField] private WoterFineControlsUdon fineControls;

        [Header("PiGUI Master Controls")]
        [SerializeField] private PigUiSlider performanceSlider;
        [SerializeField] private PigUiSwitch autoFpsSwitch;
        [SerializeField] private PigUiLedLabel statusLedLabel;

        [Header("PiGUI Fine Switches & Sliders")]
        [SerializeField] private PigUiSwitch waveMotionSwitch;
        [SerializeField] private PigUiSwitch dynamicWakesSwitch;
        [SerializeField] private PigUiSwitch shadowsSwitch;
        [SerializeField] private PigUiSwitch projectorSwitch;
        [SerializeField] private PigUiSwitch fullMirrorSwitch;
        [SerializeField] private PigUiSlider rippleSlider;
        [SerializeField] private PigUiSlider reflectionSlider;
        [SerializeField] private PigUiSlider iorSlider;
        [SerializeField] private PigUiSlider viscositySlider;

        public void OnPerformanceSliderChanged()
        {
            if (qualityController != null && performanceSlider != null)
            {
                qualityController.SetPerformanceNormalized(performanceSlider.Value);
            }
        }

        public void OnAutoFpsToggled()
        {
            if (qualityController != null && autoFpsSwitch != null)
            {
                qualityController.SetAutoFps(autoFpsSwitch.IsOn);
            }
        }

        public void OnResetPressed()
        {
            if (qualityController != null) qualityController.OnResetPressed();
        }

        public void OnFineSwitchChanged()
        {
            if (fineControls == null) return;
            int flags = 0;
            flags |= ReadPigSwitchBit(waveMotionSwitch, WoterFineControlsUdon.FlagWaveMotion, true);
            flags |= ReadPigSwitchBit(dynamicWakesSwitch, WoterFineControlsUdon.FlagDynamicWakes, false);
            flags |= ReadPigSwitchBit(shadowsSwitch, WoterFineControlsUdon.FlagShadows, false);
            flags |= ReadPigSwitchBit(projectorSwitch, WoterFineControlsUdon.FlagProjector, false);
            flags |= ReadPigSwitchBit(fullMirrorSwitch, WoterFineControlsUdon.FlagFullMirror, false);
            fineControls.ApplySwitchFlags(flags, true);
        }

        public void OnFineSliderChanged()
        {
            if (fineControls == null) return;
            float ripple = rippleSlider != null ? Mathf.Lerp(0.0f, 2.0f, rippleSlider.Value) : fineControls.activeRipple;
            float refl = reflectionSlider != null ? Mathf.Lerp(0.0f, 1.5f, reflectionSlider.Value) : fineControls.activeReflection;
            float ior = iorSlider != null ? Mathf.Lerp(1.00f, 2.00f, iorSlider.Value) : fineControls.activeIor;
            float visc = viscositySlider != null ? Mathf.Lerp(0.20f, 4.00f, viscositySlider.Value) : fineControls.activeViscosity;

            fineControls.ApplySliderValues(ripple, refl, ior, visc);
            if (qualityController != null) qualityController.MarkCustomProfile();
        }

        public void OnExternalUiRefresh()
        {
            if (qualityController == null) return;
            if (statusLedLabel != null) statusLedLabel.SetText(qualityController.statusText);
            if (performanceSlider != null) performanceSlider.SetValueWithoutNotify(qualityController.activeTier * 0.25f);
            if (autoFpsSwitch != null) autoFpsSwitch.SetOnWithoutNotify(qualityController.autoEnabled, false);
            if (fineControls == null) return;
            SyncPigSwitches(fineControls.activeSwitchFlags);
            SyncPigSliders();
        }

        private void SyncPigSwitches(int f)
        {
            if (waveMotionSwitch != null) waveMotionSwitch.SetOnWithoutNotify((f & WoterFineControlsUdon.FlagWaveMotion) != 0, false);
            if (dynamicWakesSwitch != null) dynamicWakesSwitch.SetOnWithoutNotify((f & WoterFineControlsUdon.FlagDynamicWakes) != 0, false);
            if (shadowsSwitch != null) shadowsSwitch.SetOnWithoutNotify((f & WoterFineControlsUdon.FlagShadows) != 0, false);
            if (projectorSwitch != null) projectorSwitch.SetOnWithoutNotify((f & WoterFineControlsUdon.FlagProjector) != 0, false);
            if (fullMirrorSwitch != null) fullMirrorSwitch.SetOnWithoutNotify((f & WoterFineControlsUdon.FlagFullMirror) != 0, false);
        }

        private void SyncPigSliders()
        {
            if (rippleSlider != null) rippleSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.0f, 2.0f, fineControls.activeRipple));
            if (reflectionSlider != null) reflectionSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.0f, 1.5f, fineControls.activeReflection));
            if (iorSlider != null) iorSlider.SetValueWithoutNotify(Mathf.InverseLerp(1.00f, 2.00f, fineControls.activeIor));
            if (viscositySlider != null) viscositySlider.SetValueWithoutNotify(Mathf.InverseLerp(0.20f, 4.00f, fineControls.activeViscosity));
        }

        private int ReadPigSwitchBit(PigUiSwitch sw, int bit, bool defaultOn)
        {
            bool active = sw != null ? sw.IsOn : defaultOn;
            return active ? bit : 0;
        }
    }
}
