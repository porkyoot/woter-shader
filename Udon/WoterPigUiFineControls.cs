using Is.Pig.Ui;
using UdonSharp;
using UnityEngine;

namespace Is.Pig.WoterShoder.Udon
{
    /// <summary>
    /// VRChat UdonSharp fine-tuning controls sitting on top of the performance slider for Custom profiles:
    /// switches for Wave Motion, Dynamic Wakes, Shadows, Wall Projector, and Full Mirror, plus fine sliders
    /// for Ripple Strength, Reflections, Refraction Index (IOR), and Liquid Viscosity.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class WoterPigUiFineControls : UdonSharpBehaviour
    {
        private const int FlagWaveMotion = 1;
        private const int FlagDynamicWakes = 2;
        private const int FlagShadows = 4;
        private const int FlagProjector = 8;
        private const int FlagFullMirror = 16;

        [Header("Parent Quality Controller")]
        [SerializeField] private WoterPigUiQualityController qualityController;

        [Header("Water Materials & World Targets")]
        [SerializeField] private Material[] waterMaterials;
        [SerializeField] private GameObject[] projectorObjects;
        [SerializeField] private GameObject[] dynamicWaveObjects;
        [SerializeField] private GameObject[] shadowRigObjects;
        [SerializeField] private GameObject[] fullMirrorWaterObjects;
        [SerializeField] private GameObject[] probeWaterObjects;

        [Header("Fine Toggle Switches (Custom Profile)")]
        [SerializeField] private PigUiSwitch waveMotionSwitch;
        [SerializeField] private PigUiSwitch dynamicWakesSwitch;
        [SerializeField] private PigUiSwitch shadowsSwitch;
        [SerializeField] private PigUiSwitch projectorSwitch;
        [SerializeField] private PigUiSwitch fullMirrorSwitch;

        [Header("Fine Sliders (Custom Profile)")]
        [SerializeField] private PigUiSlider rippleSlider;
        [SerializeField] private PigUiSlider reflectionSlider;
        [SerializeField] private PigUiSlider iorSlider;
        [SerializeField] private PigUiSlider viscositySlider;

        public void SyncFromTier(int tier)
        {
            int flags = 0;
            if (tier >= 1) flags |= FlagWaveMotion;
            if (tier >= 2) flags |= FlagShadows | FlagProjector;
            if (tier >= 3) flags |= FlagDynamicWakes;
            if (tier >= 4) flags |= FlagFullMirror;

            float ripple = tier == 0 ? 0.65f : 1.00f;
            float refl = 1.00f;
            if (tier == 0) refl = 0.55f;
            else if (tier == 1) refl = 0.85f;

            SyncSwitchVisuals(flags);
            SyncSliderVisuals(ripple, refl);
            ApplySwitchFlags(flags);
            ApplySliderTargets(ripple, refl, 1.3333f, 1.00f);
        }

        public void OnFineSwitchChanged()
        {
            int flags = 0;
            flags |= ReadSwitchBit(waveMotionSwitch, FlagWaveMotion, true);
            flags |= ReadSwitchBit(dynamicWakesSwitch, FlagDynamicWakes, false);
            flags |= ReadSwitchBit(shadowsSwitch, FlagShadows, false);
            flags |= ReadSwitchBit(projectorSwitch, FlagProjector, false);
            flags |= ReadSwitchBit(fullMirrorSwitch, FlagFullMirror, false);

            ApplySwitchFlags(flags);
            if (qualityController != null) qualityController.MarkCustomProfile();
        }

        private int ReadSwitchBit(PigUiSwitch sw, int bit, bool defaultOn)
        {
            bool active = sw != null ? sw.IsOn : defaultOn;
            return active ? bit : 0;
        }

        public void OnFineSliderChanged()
        {
            float ripple = rippleSlider != null ? Mathf.Lerp(0.0f, 2.0f, rippleSlider.Value) : 1.00f;
            float refl = reflectionSlider != null ? Mathf.Lerp(0.0f, 1.5f, reflectionSlider.Value) : 1.00f;
            float ior = iorSlider != null ? Mathf.Lerp(1.00f, 2.00f, iorSlider.Value) : 1.3333f;
            float visc = viscositySlider != null ? Mathf.Lerp(0.20f, 4.00f, viscositySlider.Value) : 1.00f;

            ApplySliderTargets(ripple, refl, ior, visc);
            if (qualityController != null) qualityController.MarkCustomProfile();
        }

        private void SyncSwitchVisuals(int flags)
        {
            if (waveMotionSwitch != null) waveMotionSwitch.SetOnWithoutNotify((flags & FlagWaveMotion) != 0, false);
            if (dynamicWakesSwitch != null) dynamicWakesSwitch.SetOnWithoutNotify((flags & FlagDynamicWakes) != 0, false);
            if (shadowsSwitch != null) shadowsSwitch.SetOnWithoutNotify((flags & FlagShadows) != 0, false);
            if (projectorSwitch != null) projectorSwitch.SetOnWithoutNotify((flags & FlagProjector) != 0, false);
            if (fullMirrorSwitch != null) fullMirrorSwitch.SetOnWithoutNotify((flags & FlagFullMirror) != 0, false);
        }

        private void SyncSliderVisuals(float ripple, float refl)
        {
            if (rippleSlider != null) rippleSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.0f, 2.0f, ripple));
            if (reflectionSlider != null) reflectionSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.0f, 1.5f, refl));
            if (iorSlider != null) iorSlider.SetValueWithoutNotify(Mathf.InverseLerp(1.00f, 2.00f, 1.3333f));
            if (viscositySlider != null) viscositySlider.SetValueWithoutNotify(Mathf.InverseLerp(0.20f, 4.00f, 1.00f));
        }

        private void ApplySwitchFlags(int flags)
        {
            bool anim = (flags & FlagWaveMotion) != 0;
            bool dynamic = (flags & FlagDynamicWakes) != 0;
            bool shadows = (flags & FlagShadows) != 0;
            bool projector = (flags & FlagProjector) != 0;
            bool mirror = (flags & FlagFullMirror) != 0;

            SetFloatAll("_WaveSpeed", anim ? 1.00f : 0.00f);
            SetFloatAll("_DynamicWaveStrength", dynamic ? 1.00f : 0.00f);
            SetFloatAll("_ShadowStrength", shadows ? 0.92f : 0.00f);

            SetObjectsActive(projectorObjects, projector);
            SetObjectsActive(dynamicWaveObjects, dynamic);
            SetObjectsActive(shadowRigObjects, shadows);

            if (fullMirrorWaterObjects != null && fullMirrorWaterObjects.Length > 0)
            {
                SetObjectsActive(fullMirrorWaterObjects, mirror);
                SetObjectsActive(probeWaterObjects, !mirror);
            }
        }

        private void ApplySliderTargets(float ripple, float refl, float ior, float visc)
        {
            SetFloatAll("_RippleStrength", ripple);
            SetFloatAll("_ReflectionIntensity", refl);
            SetFloatAll("_WaterIOR", ior);
            SetFloatAll("_Viscosity", visc);
        }

        private void SetFloatAll(string prop, float value)
        {
            if (waterMaterials == null) return;
            for (int i = 0; i < waterMaterials.Length; i++)
            {
                Material m = waterMaterials[i];
                if (m != null && m.HasProperty(prop)) m.SetFloat(prop, value);
            }
        }

        private void SetObjectsActive(GameObject[] objs, bool active)
        {
            if (objs == null) return;
            for (int i = 0; i < objs.Length; i++)
            {
                if (objs[i] != null) objs[i].SetActive(active);
            }
        }
    }
}
