using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    public struct WoterConsoleControlSlots
    {
        public GameObject StatusLed;
        public GameObject PerformanceSlider;
        public GameObject AutoFpsSwitch;
        public GameObject ResetButton;
        public GameObject WaveMotionSwitch;
        public GameObject DynamicWakesSwitch;
        public GameObject ShadowsSwitch;
        public GameObject ProjectorSwitch;
        public GameObject FullMirrorSwitch;
        public GameObject RippleSlider;
        public GameObject ReflectionSlider;
        public GameObject IorSlider;
        public GameObject ViscositySlider;
    }

    /// <summary>
    /// Builds the modular, reskinnable PiGUI 3D Water Control Console prefab (Prefabs/WoterControlConsole.prefab)
    /// featuring a 5-tier Performance Slider, 40 FPS Auto-Scaler toggle, and Fine Custom Controls on top.
    /// Automatically uses is.pig.ui Atoms when installed and accepts WoterControlSkinProfile overrides.
    /// </summary>
    public static class WoterPigUiConsoleBuilder
    {
        public const string ConsolePrefabFileName = "WoterControlConsole.prefab";
        public const string PigUiAtomFolder = "Packages/is.pig.ui/Prefabs/Atoms";

        [MenuItem("Tools/WoterShoder/Build PiGUI Water Control Console Prefab")]
        public static void BuildConsoleMenu()
        {
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            BuildConsolePrefab(pkgRoot, null);
        }

        public static GameObject BuildConsolePrefab(string pkgRoot, WoterControlSkinProfile skinOverride)
        {
            WoterControlSkinProfile skin = skinOverride != null
                ? skinOverride
                : WoterPigUiSkinUtility.LoadOrCreateDefaultSkin(pkgRoot);

            GameObject root = new GameObject("WoterControlConsole");
            try
            {
                Transform deck = SpawnConsoleFrame(root.transform, skin);
                WoterConsoleControlSlots slots = PopulateControlDeck(deck, skin);
                AttachAndWireControllers(root, pkgRoot, slots);
                WoterPigUiSkinUtility.ApplySkinToConsole(root, skin);

                string prefabPath = pkgRoot + "/Prefabs/" + ConsolePrefabFileName;
                string dir = Path.GetDirectoryName(prefabPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool ok);
                if (!ok || saved == null)
                {
                    throw new InvalidOperationException("Failed to save WoterControlConsole prefab at " + prefabPath);
                }

                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        public static GameObject SpawnSceneConsole(Transform parent, string pkgRoot, GameObject projectorObj)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                pkgRoot + "/Prefabs/" + ConsolePrefabFileName);
            bool needsPigUiRebuild = WoterPigUiUdonBinder.IsPigUiAndUdonAvailable()
                && (prefab == null || prefab.transform.Find("ConsoleChassis") == null);
            if (prefab == null || needsPigUiRebuild) prefab = BuildConsolePrefab(pkgRoot, null);

            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = "WoterControlConsole";
            inst.transform.localPosition = new Vector3(-2.65f, 0.0f, -1.35f);
            inst.transform.localRotation = Quaternion.Euler(0.0f, 24.0f, 0.0f);

            BindSceneObjectTargets(inst, parent, projectorObj);
            return inst;
        }

        private static Transform SpawnConsoleFrame(Transform root, WoterControlSkinProfile skin)
        {
            GameObject defaultFrame = AssetDatabase.LoadAssetAtPath<GameObject>(PigUiAtomFolder + "/Atom_ConfigConsole.prefab");
            GameObject framePrefab = skin.ResolvePrefab(skin.ConsoleFrameOverride, defaultFrame);
            if (framePrefab != null)
            {
                GameObject frame = PrefabUtility.InstantiatePrefab(framePrefab, root) as GameObject;
                if (frame == null) frame = UnityEngine.Object.Instantiate(framePrefab, root);
                frame.name = "ConsoleChassis";
                Transform existingDeck = frame.transform.Find("ControlDeck");
                if (existingDeck != null) return existingDeck;
            }

            GameObject deck = new GameObject("ControlDeck");
            deck.transform.SetParent(root, false);
            deck.transform.localPosition = new Vector3(0.0f, 0.78f, -0.07f);
            deck.transform.localEulerAngles = new Vector3(38.0f, 0.0f, 0.0f);
            return deck.transform;
        }

        private static WoterConsoleControlSlots PopulateControlDeck(Transform deck, WoterControlSkinProfile skin)
        {
            GameObject sliderAtom = skin.ResolvePrefab(skin.SliderAtomOverride, AssetDatabase.LoadAssetAtPath<GameObject>(PigUiAtomFolder + "/Atom_StarSlider.prefab"));
            GameObject switchAtom = skin.ResolvePrefab(skin.SwitchAtomOverride, AssetDatabase.LoadAssetAtPath<GameObject>(PigUiAtomFolder + "/Atom_CapsuleSwitch.prefab"));
            GameObject buttonAtom = skin.ResolvePrefab(skin.ButtonAtomOverride, AssetDatabase.LoadAssetAtPath<GameObject>(PigUiAtomFolder + "/Atom_PillButton.prefab"));
            GameObject ledAtom = skin.ResolvePrefab(skin.LedLabelAtomOverride, AssetDatabase.LoadAssetAtPath<GameObject>(PigUiAtomFolder + "/Atom_LedLabel.prefab"));

            WoterConsoleControlSlots s = new WoterConsoleControlSlots
            {
                StatusLed = SpawnAtom(ledAtom, deck, "Led_WaterStatus", new Vector3(0.0f, 0.19f, -0.01f)),
                PerformanceSlider = SpawnAtom(sliderAtom, deck, "Slider_PerformanceProfile", new Vector3(-0.08f, 0.11f, -0.01f)),
                AutoFpsSwitch = SpawnAtom(switchAtom, deck, "Switch_Auto40Fps", new Vector3(0.14f, 0.11f, -0.01f)),
                ResetButton = SpawnAtom(buttonAtom, deck, "Button_ResetAuto", new Vector3(0.24f, 0.11f, -0.01f)),
                WaveMotionSwitch = SpawnAtom(switchAtom, deck, "Switch_WaveMotion", new Vector3(-0.22f, 0.03f, -0.01f)),
                DynamicWakesSwitch = SpawnAtom(switchAtom, deck, "Switch_DynamicWakes", new Vector3(-0.11f, 0.03f, -0.01f)),
                ShadowsSwitch = SpawnAtom(switchAtom, deck, "Switch_Shadows", new Vector3(0.00f, 0.03f, -0.01f)),
                ProjectorSwitch = SpawnAtom(switchAtom, deck, "Switch_WallProjector", new Vector3(0.11f, 0.03f, -0.01f)),
                FullMirrorSwitch = SpawnAtom(switchAtom, deck, "Switch_FullMirror", new Vector3(0.22f, 0.03f, -0.01f)),
                RippleSlider = SpawnAtom(sliderAtom, deck, "Slider_RippleStrength", new Vector3(-0.14f, -0.05f, -0.01f)),
                ReflectionSlider = SpawnAtom(sliderAtom, deck, "Slider_Reflections", new Vector3(0.14f, -0.05f, -0.01f)),
                IorSlider = SpawnAtom(sliderAtom, deck, "Slider_RefractionIOR", new Vector3(-0.14f, -0.13f, -0.01f)),
                ViscositySlider = SpawnAtom(sliderAtom, deck, "Slider_LiquidViscosity", new Vector3(0.14f, -0.13f, -0.01f))
            };

            ConfigureControlHints(s);
            return s;
        }

        private static void ConfigureControlHints(WoterConsoleControlSlots s)
        {
            ConfigureSliderDefaults(s.PerformanceSlider, "Performance Profile (Potato -> Ultra)", 0.75f, 0.25f);
            ConfigureSliderDefaults(s.RippleSlider, "Wave Ripple Strength", 0.50f, 0.05f);
            ConfigureSliderDefaults(s.ReflectionSlider, "Reflection Brightness", 0.67f, 0.05f);
            ConfigureSliderDefaults(s.IorSlider, "Refraction Index (1.333 = Water)", 0.3333f, 0.02f);
            ConfigureSliderDefaults(s.ViscositySlider, "Liquid Viscosity (1.0 = Water)", 0.2105f, 0.04f);

            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.AutoFpsSwitch), "interactionText", "Auto 40 FPS Target");
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.AutoFpsSwitch), "defaultOn", true);
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.ResetButton), "interactionText", "Reset to Auto 40 FPS");
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.WaveMotionSwitch), "interactionText", "Toggle Wave Motion");
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.DynamicWakesSwitch), "interactionText", "Toggle Dynamic Wakes");
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.ShadowsSwitch), "interactionText", "Toggle Water Shadows");
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.ProjectorSwitch), "interactionText", "Toggle Wall & Ceiling Light");
            WoterPigUiUdonBinder.SetField(WoterPigUiUdonBinder.FindPigUiComponent(s.FullMirrorSwitch), "interactionText", "Toggle Full VRChat Mirror");
        }

        private static void ConfigureSliderDefaults(GameObject go, string hint, float defaultVal, float step)
        {
            Component comp = WoterPigUiUdonBinder.FindPigUiComponent(go);
            if (comp == null) return;
            WoterPigUiUdonBinder.SetField(comp, "interactionText", hint);
            WoterPigUiUdonBinder.SetField(comp, "defaultValue", defaultVal);
            WoterPigUiUdonBinder.SetField(comp, "stepSize", step);
        }

        private static void AttachAndWireControllers(GameObject root, string pkgRoot, WoterConsoleControlSlots s)
        {
            Material surfaceMat = AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + WoterPrefabBuilder.FloorMaterialFileName);
            Material projMat = AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + WoterProjectorPrefabBuilder.ProjectorMaterialFileName);

            WoterAdaptiveQualityController fallbackCtrl = root.AddComponent<WoterAdaptiveQualityController>();
            fallbackCtrl.ConfigureTargets(surfaceMat, floorMat, projMat, null);
            if (!WoterPigUiUdonBinder.IsPigUiAndUdonAvailable()) return;

            Component qualityUdon = WoterPigUiUdonBinder.TryAddUdonBehaviour(root, WoterPigUiUdonBinder.QualityControllerTypeName);
            Component fineUdon = WoterPigUiUdonBinder.TryAddUdonBehaviour(root, WoterPigUiUdonBinder.FineControlsTypeName);
            if (qualityUdon == null || fineUdon == null) return;

            WoterPigUiUdonBinder.SetField(qualityUdon, "performanceSlider", WoterPigUiUdonBinder.FindPigUiComponent(s.PerformanceSlider));
            WoterPigUiUdonBinder.SetField(qualityUdon, "autoFpsSwitch", WoterPigUiUdonBinder.FindPigUiComponent(s.AutoFpsSwitch));
            WoterPigUiUdonBinder.SetField(qualityUdon, "statusLedLabel", WoterPigUiUdonBinder.FindPigUiComponent(s.StatusLed));
            WoterPigUiUdonBinder.SetField(qualityUdon, "fineControls", fineUdon);
            WoterPigUiUdonBinder.SetField(fineUdon, "qualityController", qualityUdon);
            WoterPigUiUdonBinder.SetObjectArray(fineUdon, "waterMaterials", new UnityEngine.Object[] { surfaceMat, floorMat, projMat });

            GameObject[] fineSwitches = { s.WaveMotionSwitch, s.DynamicWakesSwitch, s.ShadowsSwitch, s.ProjectorSwitch, s.FullMirrorSwitch };
            string[] swFields = { "waveMotionSwitch", "dynamicWakesSwitch", "shadowsSwitch", "projectorSwitch", "fullMirrorSwitch" };
            for (int i = 0; i < fineSwitches.Length; i++)
            {
                WoterPigUiUdonBinder.SetField(fineUdon, swFields[i], WoterPigUiUdonBinder.FindPigUiComponent(fineSwitches[i]));
                WoterPigUiUdonBinder.WirePigUiControlEvent(fineSwitches[i], fineUdon, "onToggleEvent", "OnFineSwitchChanged");
            }

            GameObject[] fineSliders = { s.RippleSlider, s.ReflectionSlider, s.IorSlider, s.ViscositySlider };
            string[] slFields = { "rippleSlider", "reflectionSlider", "iorSlider", "viscositySlider" };
            for (int i = 0; i < fineSliders.Length; i++)
            {
                WoterPigUiUdonBinder.SetField(fineUdon, slFields[i], WoterPigUiUdonBinder.FindPigUiComponent(fineSliders[i]));
                WoterPigUiUdonBinder.WirePigUiControlEvent(fineSliders[i], fineUdon, "onValueChangedEvent", "OnFineSliderChanged");
            }

            WoterPigUiUdonBinder.WirePigUiControlEvent(s.PerformanceSlider, qualityUdon, "onValueChangedEvent", "OnPerformanceSliderChanged");
            WoterPigUiUdonBinder.WirePigUiControlEvent(s.AutoFpsSwitch, qualityUdon, "onToggleEvent", "OnAutoFpsToggled");
            WoterPigUiUdonBinder.WirePigUiControlEvent(s.ResetButton, qualityUdon, "customEventName", "OnResetPressed");
        }

        private static void BindSceneObjectTargets(GameObject consoleInst, Transform showcaseRoot, GameObject projectorObj)
        {
            Transform fieldTf = showcaseRoot != null ? showcaseRoot.Find(WoterDynamicWaveDemoBuilder.WaveFieldObjectName) : null;
            WoterAdaptiveQualityController fallback = consoleInst.GetComponent<WoterAdaptiveQualityController>();
            if (fallback != null && projectorObj != null)
            {
                WoterPigUiUdonBinder.SetField(fallback, "_projectorObject", projectorObj);
                if (fieldTf != null)
                {
                    WoterPigUiUdonBinder.SetField(fallback, "_dynamicWaveField", fieldTf.GetComponent<WoterDynamicWaveField>());
                    WoterPigUiUdonBinder.SetField(fallback, "_realtimeShadowMap", fieldTf.GetComponent<WoterRealtimeSunShadowMap>());
                }
            }

            Type fineType = Type.GetType(WoterPigUiUdonBinder.FineControlsTypeName);
            Component fineUdon = fineType != null ? consoleInst.GetComponent(fineType) : null;
            if (fineUdon == null) return;
            if (projectorObj != null) WoterPigUiUdonBinder.SetObjectArray(fineUdon, "projectorObjects", new UnityEngine.Object[] { projectorObj });
            if (fieldTf != null) WoterPigUiUdonBinder.SetObjectArray(fineUdon, "dynamicWaveObjects", new UnityEngine.Object[] { fieldTf.gameObject });
        }

        private static GameObject SpawnAtom(GameObject prefab, Transform parent, string name, Vector3 localPos)
        {
            GameObject inst = null;
            if (prefab != null)
            {
                inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            }
            else
            {
                inst = new GameObject(name);
            }

            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            return inst;
        }
    }
}
