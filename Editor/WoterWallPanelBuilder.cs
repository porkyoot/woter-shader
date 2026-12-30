using System;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Is.Pig.WoterShoder.Editor
{
    public struct WoterWallPanelControls
    {
        public Text StatusText;
        public Slider PerformanceSlider;
        public Toggle AutoFpsToggle;
        public Button ResetButton;
        public Toggle WaveMotionToggle;
        public Toggle DynamicWakesToggle;
        public Toggle ShadowsToggle;
        public Toggle ProjectorToggle;
        public Toggle FullMirrorToggle;
        public Slider RippleSlider;
        public Slider ReflectionSlider;
        public Slider IorSlider;
        public Slider ViscositySlider;
    }

    /// <summary>
    /// Builds the wall-mountable Water Control Panel prefab (Prefabs/WoterWallControlPanel.prefab)
    /// that works cleanly in any VRChat or Unity scene with zero external UI dependencies.
    /// </summary>
    public static class WoterWallPanelBuilder
    {
        public const string WallPanelPrefabFileName = "WoterWallControlPanel.prefab";

        [MenuItem("Tools/WoterShoder/Build Wall-Mountable Water Control Panel Prefab")]
        public static void BuildWallPanelMenu()
        {
            BuildWallPanelPrefab(WoterPrefabBuilder.ResolvePackageAssetRoot(), null);
        }

        public static GameObject BuildWallPanelPrefab(string pkgRoot, WoterControlSkinProfile skinOverride)
        {
            WoterControlSkinProfile skin = skinOverride != null
                ? skinOverride
                : WoterPigUiSkinUtility.LoadOrCreateDefaultSkin(pkgRoot);

            return WoterPigUiSkinUtility.SaveControlPrefab(
                pkgRoot + "/Prefabs/" + WallPanelPrefabFileName,
                "WoterWallControlPanel",
                root =>
                {
                    RectTransform canvasRt = WoterWallPanelUguiFactory.CreateWallBoardAndCanvas(root.transform, skin, out Text status);
                    WoterWallPanelControls controls = PopulatePanelWidgets(canvasRt, skin, status);
                    AttachAndWirePanelControllers(root, pkgRoot, controls);
                });
        }

        public static GameObject SpawnMountedWallPanel(Transform parent, string pkgRoot, GameObject projectorObj)
        {
            GameObject prefab = BuildWallPanelPrefab(pkgRoot, null);
            GameObject wallPost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallPost.name = "WaterControlSignWall";
            wallPost.transform.SetParent(parent, false);
            wallPost.transform.localPosition = new Vector3(-2.85f, 1.05f, -0.45f);
            wallPost.transform.localRotation = Quaternion.Euler(0.0f, 22.0f, 0.0f);
            wallPost.transform.localScale = new Vector3(1.12f, 2.10f, 0.16f);

            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = "WoterWallControlPanel";
            inst.transform.localPosition = wallPost.transform.localPosition + wallPost.transform.forward * -0.095f + Vector3.up * 0.35f;
            inst.transform.localRotation = wallPost.transform.localRotation;

            WoterPigUiUdonBinder.BindSceneObjectTargets(inst, parent, projectorObj);
            return inst;
        }

        private static WoterWallPanelControls PopulatePanelWidgets(
            RectTransform rt,
            WoterControlSkinProfile skin,
            Text status)
        {
            Color accent = skin != null ? skin.LedTextAccent : new Color(0.36f, 0.92f, 0.96f, 1.0f);
            Color onCol = skin != null ? skin.SwitchOnColor : new Color(0.32f, 0.94f, 0.84f, 1.0f);

            WoterWallPanelControls c = new WoterWallPanelControls { StatusText = status };
            c.PerformanceSlider = WoterWallPanelUguiFactory.CreateLabeledSlider(
                rt, new WoterPanelWidgetSpec("Slider_PerformanceProfile", "Performance Profile  (Potato | Low | Med | High | Ultra)", new Vector2(-135.0f, 168.0f), new Vector2(560.0f, 68.0f), accent), 0.75f);
            c.AutoFpsToggle = WoterWallPanelUguiFactory.CreateLabeledToggle(
                rt, new WoterPanelWidgetSpec("Toggle_Auto40Fps", "Auto 40 FPS", new Vector2(230.0f, 180.0f), new Vector2(150.0f, 40.0f), onCol), true);
            c.ResetButton = WoterWallPanelUguiFactory.CreateLabeledButton(
                rt, new WoterPanelWidgetSpec("Button_ResetAuto", "Reset Auto", new Vector2(365.0f, 180.0f), new Vector2(110.0f, 40.0f), new Color(0.18f, 0.42f, 0.56f, 1.0f)));

            WoterWallPanelUguiFactory.CreateLabel(
                rt, new WoterPanelWidgetSpec("CustomHeader", "FINE CUSTOM CONTROLS  (Overrides Profile -> CUSTOM)", new Vector2(0.0f, 82.0f), new Vector2(840.0f, 30.0f), new Color(0.68f, 0.84f, 0.96f, 1.0f)), 18);

            c.WaveMotionToggle = WoterWallPanelUguiFactory.CreateLabeledToggle(rt, new WoterPanelWidgetSpec("Toggle_WaveMotion", "Waves", new Vector2(-336.0f, 32.0f), new Vector2(154.0f, 42.0f), onCol), true);
            c.DynamicWakesToggle = WoterWallPanelUguiFactory.CreateLabeledToggle(rt, new WoterPanelWidgetSpec("Toggle_DynamicWakes", "Wakes", new Vector2(-168.0f, 32.0f), new Vector2(154.0f, 42.0f), onCol), true);
            c.ShadowsToggle = WoterWallPanelUguiFactory.CreateLabeledToggle(rt, new WoterPanelWidgetSpec("Toggle_Shadows", "Shadows", new Vector2(0.0f, 32.0f), new Vector2(154.0f, 42.0f), onCol), true);
            c.ProjectorToggle = WoterWallPanelUguiFactory.CreateLabeledToggle(rt, new WoterPanelWidgetSpec("Toggle_WallProjector", "Wall Light", new Vector2(168.0f, 32.0f), new Vector2(154.0f, 42.0f), onCol), true);
            c.FullMirrorToggle = WoterWallPanelUguiFactory.CreateLabeledToggle(rt, new WoterPanelWidgetSpec("Toggle_FullMirror", "Full Mirror", new Vector2(336.0f, 32.0f), new Vector2(154.0f, 42.0f), onCol), false);

            c.RippleSlider = WoterWallPanelUguiFactory.CreateLabeledSlider(rt, new WoterPanelWidgetSpec("Slider_RippleStrength", "Wave Ripple Strength", new Vector2(-215.0f, -80.0f), new Vector2(390.0f, 64.0f), accent), 0.50f);
            c.ReflectionSlider = WoterWallPanelUguiFactory.CreateLabeledSlider(rt, new WoterPanelWidgetSpec("Slider_Reflections", "Reflection Brightness", new Vector2(215.0f, -80.0f), new Vector2(390.0f, 64.0f), accent), 0.67f);
            c.IorSlider = WoterWallPanelUguiFactory.CreateLabeledSlider(rt, new WoterPanelWidgetSpec("Slider_RefractionIOR", "Refraction Index (Water = 1.333)", new Vector2(-215.0f, -185.0f), new Vector2(390.0f, 64.0f), accent), 0.3333f);
            c.ViscositySlider = WoterWallPanelUguiFactory.CreateLabeledSlider(rt, new WoterPanelWidgetSpec("Slider_LiquidViscosity", "Liquid Viscosity (Water = 1.0)", new Vector2(215.0f, -185.0f), new Vector2(390.0f, 64.0f), accent), 0.2105f);
            return c;
        }

        private static void AttachAndWirePanelControllers(GameObject root, string pkgRoot, WoterWallPanelControls c)
        {
            Material surfaceMat = AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + WoterPrefabBuilder.MaterialFileName);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + WoterPrefabBuilder.FloorMaterialFileName);
            Material projMat = AssetDatabase.LoadAssetAtPath<Material>(pkgRoot + "/Materials/" + WoterProjectorPrefabBuilder.ProjectorMaterialFileName);

            WoterAdaptiveQualityController fallback = root.AddComponent<WoterAdaptiveQualityController>();
            fallback.ConfigureTargets(surfaceMat, floorMat, projMat, null);
            if (!WoterPigUiUdonBinder.IsCoreUdonAvailable()) return;

            Component qualityUdon = WoterPigUiUdonBinder.TryAddUdonBehaviour(root, WoterPigUiUdonBinder.QualityControllerTypeName);
            Component fineUdon = WoterPigUiUdonBinder.TryAddUdonBehaviour(root, WoterPigUiUdonBinder.FineControlsTypeName);
            if (qualityUdon == null || fineUdon == null) return;

            WoterPigUiUdonBinder.SetField(qualityUdon, "fineControls", fineUdon);
            WoterPigUiUdonBinder.SetField(qualityUdon, "uguiPerformanceSlider", c.PerformanceSlider);
            WoterPigUiUdonBinder.SetField(qualityUdon, "uguiAutoFpsToggle", c.AutoFpsToggle);
            WoterPigUiUdonBinder.SetField(qualityUdon, "uguiStatusText", c.StatusText);

            WoterPigUiUdonBinder.SetField(fineUdon, "qualityController", qualityUdon);
            WoterPigUiUdonBinder.SetObjectArray(fineUdon, "waterMaterials", new UnityEngine.Object[] { surfaceMat, floorMat, projMat });
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiWaveMotionToggle", c.WaveMotionToggle);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiDynamicWakesToggle", c.DynamicWakesToggle);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiShadowsToggle", c.ShadowsToggle);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiProjectorToggle", c.ProjectorToggle);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiFullMirrorToggle", c.FullMirrorToggle);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiRippleSlider", c.RippleSlider);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiReflectionSlider", c.ReflectionSlider);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiIorSlider", c.IorSlider);
            WoterPigUiUdonBinder.SetField(fineUdon, "uguiViscositySlider", c.ViscositySlider);

            WireUguiEventsToUdon(qualityUdon, fineUdon, c);
            WoterUdonProgramAssetUtility.SyncProxyToBackingUdon(qualityUdon);
            WoterUdonProgramAssetUtility.SyncProxyToBackingUdon(fineUdon);
            UnityEngine.Object.DestroyImmediate(fallback);
        }

        private static void WireUguiEventsToUdon(Component qualityUdon, Component fineUdon, WoterWallPanelControls c)
        {
            UnityEngine.Object qBack = WoterPigUiUdonBinder.ResolveBackingUdon(qualityUdon);
            UnityEngine.Object fBack = WoterPigUiUdonBinder.ResolveBackingUdon(fineUdon);
            UnityAction<string> sendQ = ResolveSendCustomEvent(qBack);
            UnityAction<string> sendF = ResolveSendCustomEvent(fBack);
            if (sendQ == null || sendF == null) return;

            UnityEventTools.AddStringPersistentListener(c.PerformanceSlider.onValueChanged, sendQ, "OnUguiMasterChanged");
            UnityEventTools.AddStringPersistentListener(c.AutoFpsToggle.onValueChanged, sendQ, "OnUguiMasterChanged");
            UnityEventTools.AddStringPersistentListener(c.ResetButton.onClick, sendQ, "OnResetPressed");

            Toggle[] toggles = { c.WaveMotionToggle, c.DynamicWakesToggle, c.ShadowsToggle, c.ProjectorToggle, c.FullMirrorToggle };
            for (int i = 0; i < toggles.Length; i++)
            {
                UnityEventTools.AddStringPersistentListener(toggles[i].onValueChanged, sendF, "OnUguiSwitchChanged");
            }

            Slider[] sliders = { c.RippleSlider, c.ReflectionSlider, c.IorSlider, c.ViscositySlider };
            for (int i = 0; i < sliders.Length; i++)
            {
                UnityEventTools.AddStringPersistentListener(sliders[i].onValueChanged, sendF, "OnUguiSliderChanged");
            }
        }

        private static UnityAction<string> ResolveSendCustomEvent(UnityEngine.Object backingUdon)
        {
            if (backingUdon == null) return null;
            System.Reflection.MethodInfo m = backingUdon.GetType().GetMethod("SendCustomEvent", new[] { typeof(string) });
            if (m == null) return null;
            return Delegate.CreateDelegate(typeof(UnityAction<string>), backingUdon, m) as UnityAction<string>;
        }
    }
}
