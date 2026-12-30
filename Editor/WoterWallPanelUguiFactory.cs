using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Is.Pig.WoterShoder.Editor
{
    public struct WoterPanelWidgetSpec
    {
        public string Name;
        public string Label;
        public Vector2 Pos;
        public Vector2 Size;
        public Color Accent;

        public WoterPanelWidgetSpec(string name, string label, Vector2 pos, Vector2 size, Color accent)
        {
            Name = name;
            Label = label;
            Pos = pos;
            Size = size;
            Accent = accent;
        }
    }

    /// <summary>
    /// Builds clean, reskinnable World-Space Unity uGUI widgets (backing board, Canvas + VRCUiShape,
    /// Sliders, Toggles, Buttons, and Labels) for WoterWallControlPanel.prefab.
    /// </summary>
    public static class WoterWallPanelUguiFactory
    {
        public static RectTransform CreateWallBoardAndCanvas(
            Transform parent,
            WoterControlSkinProfile skin,
            out Text statusText)
        {
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "PanelBacking_Chassis";
            board.transform.SetParent(parent, false);
            board.transform.localPosition = new Vector3(0.0f, 0.0f, 0.012f);
            board.transform.localScale = new Vector3(0.92f, 0.70f, 0.024f);

            Material backingMat = skin != null && skin.ChassisMaterial != null
                ? skin.ChassisMaterial
                : LoadOrCreateBackingMaterial();
            if (backingMat != null) board.GetComponent<Renderer>().sharedMaterial = backingMat;

            GameObject canvasGo = new GameObject("PanelCanvas");
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.localPosition = new Vector3(0.0f, 0.0f, -0.002f);
            canvasGo.transform.localScale = Vector3.one * 0.001f;

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<GraphicRaycaster>();
            TryAddVrcUiShape(canvasGo);

            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(900.0f, 680.0f);

            Image bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.10f, 0.16f, 0.96f);

            Color accent = skin != null ? skin.LedTextAccent : new Color(0.45f, 0.92f, 1.0f, 1.0f);
            CreateLabel(rt, new WoterPanelWidgetSpec("TitleText", "WOTER SHODER  //  WATER CONTROLS", new Vector2(0.0f, 302.0f), new Vector2(840.0f, 44.0f), accent), 28);
            statusText = CreateLabel(rt, new WoterPanelWidgetSpec("StatusText", "WATER: HIGH | 60 FPS | AUTO", new Vector2(0.0f, 256.0f), new Vector2(840.0f, 38.0f), Color.white), 22);
            return rt;
        }

        public static Slider CreateLabeledSlider(RectTransform parent, WoterPanelWidgetSpec spec, float defaultVal)
        {
            GameObject holder = CreateRect(parent, spec.Name, spec.Pos, spec.Size);
            RectTransform hRt = holder.GetComponent<RectTransform>();
            CreateLabel(hRt, new WoterPanelWidgetSpec("Label", spec.Label, new Vector2(0.0f, 20.0f), new Vector2(spec.Size.x, 28.0f), new Color(0.86f, 0.93f, 1.0f, 1.0f)), 19);

            GameObject sliderGo = CreateRect(hRt, "Slider", new Vector2(0.0f, -14.0f), new Vector2(spec.Size.x, 30.0f));
            Image track = sliderGo.AddComponent<Image>();
            track.color = new Color(0.16f, 0.22f, 0.32f, 1.0f);

            GameObject fillArea = CreateRect(sliderGo.GetComponent<RectTransform>(), "FillArea", Vector2.zero, new Vector2(spec.Size.x - 16.0f, 14.0f));
            GameObject fillGo = CreateRect(fillArea.GetComponent<RectTransform>(), "Fill", Vector2.zero, Vector2.zero);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.color = spec.Accent;

            GameObject handleArea = CreateRect(sliderGo.GetComponent<RectTransform>(), "HandleArea", Vector2.zero, new Vector2(spec.Size.x - 24.0f, 30.0f));
            GameObject handleGo = CreateRect(handleArea.GetComponent<RectTransform>(), "Handle", Vector2.zero, new Vector2(26.0f, 32.0f));
            Image handleImg = handleGo.AddComponent<Image>();
            handleImg.color = Color.white;

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleImg;
            slider.minValue = 0.0f;
            slider.maxValue = 1.0f;
            slider.value = Mathf.Clamp01(defaultVal);
            return slider;
        }

        public static Toggle CreateLabeledToggle(RectTransform parent, WoterPanelWidgetSpec spec, bool defaultOn)
        {
            GameObject go = CreateRect(parent, spec.Name, spec.Pos, spec.Size);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.14f, 0.19f, 0.28f, 1.0f);

            RectTransform gRt = go.GetComponent<RectTransform>();
            GameObject checkGo = CreateRect(gRt, "Checkmark", new Vector2(-spec.Size.x * 0.5f + 22.0f, 0.0f), new Vector2(22.0f, 22.0f));
            Image checkImg = checkGo.AddComponent<Image>();
            checkImg.color = spec.Accent;

            Text txt = CreateLabel(gRt, new WoterPanelWidgetSpec("Label", spec.Label, new Vector2(16.0f, 0.0f), new Vector2(spec.Size.x - 42.0f, spec.Size.y), Color.white), 17);
            txt.alignment = TextAnchor.MiddleLeft;

            Toggle toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = bg;
            toggle.graphic = checkImg;
            toggle.isOn = defaultOn;
            return toggle;
        }

        public static Button CreateLabeledButton(RectTransform parent, WoterPanelWidgetSpec spec)
        {
            GameObject go = CreateRect(parent, spec.Name, spec.Pos, spec.Size);
            Image bg = go.AddComponent<Image>();
            bg.color = spec.Accent;

            CreateLabel(go.GetComponent<RectTransform>(), new WoterPanelWidgetSpec("Label", spec.Label, Vector2.zero, spec.Size, Color.white), 18);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            return btn;
        }

        public static Text CreateLabel(RectTransform parent, WoterPanelWidgetSpec spec, int fontSize)
        {
            GameObject go = CreateRect(parent, spec.Name, spec.Pos, spec.Size);
            Text txt = go.AddComponent<Text>();
            txt.text = spec.Label;
            txt.fontSize = fontSize;
            txt.color = spec.Accent;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (txt.font == null) txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return txt;
        }

        private static GameObject CreateRect(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static void TryAddVrcUiShape(GameObject canvasGo)
        {
            Type shapeType = Type.GetType("VRC.SDK3.Components.VRCUiShape, VRCSDK3");
            if (shapeType != null && canvasGo.GetComponent(shapeType) == null)
            {
                canvasGo.AddComponent(shapeType);
            }
        }

        private static Material LoadOrCreateBackingMaterial()
        {
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            string matPath = pkgRoot + "/Materials/WoterPanelBacking.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null) return mat;

            Shader std = Shader.Find("Standard");
            if (std == null) return null;
            mat = new Material(std) { name = "WoterPanelBacking" };
            mat.color = new Color(0.11f, 0.14f, 0.20f, 1.0f);
            mat.SetFloat("_Glossiness", 0.28f);
            AssetDatabase.CreateAsset(mat, matPath);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
