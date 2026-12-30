using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace Is.Pig.WoterShoder.Udon
{
    /// <summary>
    /// Core VRChat UdonSharp fine-tuning controls for Custom water profiles (zero PiGUI dependency).
    /// Works directly with standard Unity uGUI Toggles/Sliders or driven by optional WoterPigUiAdapter.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class WoterFineControlsUdon : UdonSharpBehaviour
    {
        public const int FlagWaveMotion = 1;
        public const int FlagDynamicWakes = 2;
        public const int FlagShadows = 4;
        public const int FlagProjector = 8;
        public const int FlagFullMirror = 16;

        [Header("Parent Quality Controller")]
        [SerializeField] private WoterQualityUdonController qualityController;

        [Header("Water Materials & World Targets")]
        [SerializeField] private Material[] waterMaterials;
        [SerializeField] private GameObject[] projectorObjects;
        [SerializeField] private GameObject[] dynamicWaveObjects;
        [SerializeField] private GameObject[] shadowRigObjects;
        [SerializeField] private GameObject[] fullMirrorWaterObjects;
        [SerializeField] private GameObject[] probeWaterObjects;

        [Header("Optional Standard Unity uGUI Fallback Controls")]
        [SerializeField] private Toggle uguiWaveMotionToggle;
        [SerializeField] private Toggle uguiDynamicWakesToggle;
        [SerializeField] private Toggle uguiShadowsToggle;
        [SerializeField] private Toggle uguiProjectorToggle;
        [SerializeField] private Toggle uguiFullMirrorToggle;
        [SerializeField] private Slider uguiRippleSlider;
        [SerializeField] private Slider uguiReflectionSlider;
        [SerializeField] private Slider uguiIorSlider;
        [SerializeField] private Slider uguiViscositySlider;

        [HideInInspector] public int activeSwitchFlags = FlagWaveMotion | FlagDynamicWakes | FlagShadows | FlagProjector;
        [HideInInspector] public float activeRipple = 1.00f;
        [HideInInspector] public float activeReflection = 1.00f;
        [HideInInspector] public float activeIor = 1.3333f;
        [HideInInspector] public float activeViscosity = 1.00f;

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

            ApplySwitchFlags(flags, false);
            ApplySliderValues(ripple, refl, 1.3333f, 1.00f);
            SyncUguiToggles();
            SyncUguiSliders();
        }

        public void OnUguiSwitchChanged()
        {
            int flags = 0;
            flags |= ReadToggleBit(uguiWaveMotionToggle, FlagWaveMotion, true);
            flags |= ReadToggleBit(uguiDynamicWakesToggle, FlagDynamicWakes, false);
            flags |= ReadToggleBit(uguiShadowsToggle, FlagShadows, false);
            flags |= ReadToggleBit(uguiProjectorToggle, FlagProjector, false);
            flags |= ReadToggleBit(uguiFullMirrorToggle, FlagFullMirror, false);
            ApplySwitchFlags(flags, true);
        }

        public void OnUguiSliderChanged()
        {
            float ripple = uguiRippleSlider != null ? Mathf.Lerp(0.0f, 2.0f, uguiRippleSlider.value) : activeRipple;
            float refl = uguiReflectionSlider != null ? Mathf.Lerp(0.0f, 1.5f, uguiReflectionSlider.value) : activeReflection;
            float ior = uguiIorSlider != null ? Mathf.Lerp(1.00f, 2.00f, uguiIorSlider.value) : activeIor;
            float visc = uguiViscositySlider != null ? Mathf.Lerp(0.20f, 4.00f, uguiViscositySlider.value) : activeViscosity;

            ApplySliderValues(ripple, refl, ior, visc);
            if (qualityController != null) qualityController.MarkCustomProfile();
        }

        public void ApplySwitchFlags(int flags, bool markCustom)
        {
            activeSwitchFlags = flags;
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

            if (markCustom && qualityController != null) qualityController.MarkCustomProfile();
        }

        public void ApplySliderValues(float ripple, float refl, float ior, float visc)
        {
            activeRipple = ripple;
            activeReflection = refl;
            activeIor = ior;
            activeViscosity = visc;

            SetFloatAll("_RippleStrength", ripple);
            SetFloatAll("_ReflectionIntensity", refl);
            SetFloatAll("_WaterIOR", ior);
            SetFloatAll("_Viscosity", visc);
        }

        private void SyncUguiToggles()
        {
            if (uguiWaveMotionToggle != null) uguiWaveMotionToggle.SetIsOnWithoutNotify((activeSwitchFlags & FlagWaveMotion) != 0);
            if (uguiDynamicWakesToggle != null) uguiDynamicWakesToggle.SetIsOnWithoutNotify((activeSwitchFlags & FlagDynamicWakes) != 0);
            if (uguiShadowsToggle != null) uguiShadowsToggle.SetIsOnWithoutNotify((activeSwitchFlags & FlagShadows) != 0);
            if (uguiProjectorToggle != null) uguiProjectorToggle.SetIsOnWithoutNotify((activeSwitchFlags & FlagProjector) != 0);
            if (uguiFullMirrorToggle != null) uguiFullMirrorToggle.SetIsOnWithoutNotify((activeSwitchFlags & FlagFullMirror) != 0);
        }

        private void SyncUguiSliders()
        {
            if (uguiRippleSlider != null) uguiRippleSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.0f, 2.0f, activeRipple));
            if (uguiReflectionSlider != null) uguiReflectionSlider.SetValueWithoutNotify(Mathf.InverseLerp(0.0f, 1.5f, activeReflection));
            if (uguiIorSlider != null) uguiIorSlider.SetValueWithoutNotify(Mathf.InverseLerp(1.00f, 2.00f, activeIor));
            if (uguiViscositySlider != null) uguiViscositySlider.SetValueWithoutNotify(Mathf.InverseLerp(0.20f, 4.00f, activeViscosity));
        }

        private int ReadToggleBit(Toggle t, int bit, bool defaultOn)
        {
            bool active = t != null ? t.isOn : defaultOn;
            return active ? bit : 0;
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
