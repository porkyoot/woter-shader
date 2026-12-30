using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Reflection-based binder connecting core VRChat UdonSharp controllers (zero PiGUI dependency)
    /// and optional is.pig.ui 3D controls (WoterPigUiAdapter) without hard compile-time dependencies.
    /// </summary>
    public static class WoterPigUiUdonBinder
    {
        public const string QualityControllerTypeName = "Is.Pig.WoterShoder.Udon.WoterQualityUdonController, Is.Pig.WoterShoder.Udon";
        public const string FineControlsTypeName = "Is.Pig.WoterShoder.Udon.WoterFineControlsUdon, Is.Pig.WoterShoder.Udon";
        public const string PigUiAdapterTypeName = "Is.Pig.WoterShoder.Udon.PigUi.WoterPigUiAdapter, Is.Pig.WoterShoder.Udon.PigUi";
        public const string UdonSharpEditorUtilTypeName = "UdonSharpEditor.UdonSharpEditorUtility, UdonSharp.Editor";

        public static bool IsCoreUdonAvailable()
        {
            return Type.GetType(QualityControllerTypeName) != null
                && Type.GetType(FineControlsTypeName) != null;
        }

        public static bool IsOptionalPigUiAvailable()
        {
            return IsCoreUdonAvailable() && Type.GetType(PigUiAdapterTypeName) != null;
        }

        public static Component TryAddUdonBehaviour(GameObject target, string fullTypeName)
        {
            Type t = Type.GetType(fullTypeName);
            if (t == null || target == null) return null;

            Type udonUtil = Type.GetType(UdonSharpEditorUtilTypeName);
            if (udonUtil != null)
            {
                MethodInfo addGeneric = udonUtil.GetMethod("AddComponent", new[] { typeof(GameObject) });
                if (addGeneric != null && addGeneric.IsGenericMethodDefinition)
                {
                    return addGeneric.MakeGenericMethod(t).Invoke(null, new object[] { target }) as Component;
                }
            }

            return target.AddComponent(t);
        }

        public static UnityEngine.Object ResolveBackingUdon(Component udonSharpBehaviour)
        {
            if (udonSharpBehaviour == null) return null;
            Type udonUtil = Type.GetType(UdonSharpEditorUtilTypeName);
            if (udonUtil == null) return udonSharpBehaviour;

            MethodInfo getBacking = udonUtil.GetMethod("GetBackingUdonBehaviour", BindingFlags.Public | BindingFlags.Static);
            if (getBacking == null) return udonSharpBehaviour;
            return getBacking.Invoke(null, new object[] { udonSharpBehaviour }) as UnityEngine.Object;
        }

        public static void SetField(UnityEngine.Object target, string fieldName, object value)
        {
            if (target == null || string.IsNullOrEmpty(fieldName)) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null) return;

            switch (value)
            {
                case UnityEngine.Object obj: prop.objectReferenceValue = obj; break;
                case string str: prop.stringValue = str; break;
                case float f: prop.floatValue = f; break;
                case int iv: prop.intValue = iv; break;
                case bool b: prop.boolValue = b; break;
                default: return;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetObjectArray(UnityEngine.Object target, string fieldName, UnityEngine.Object[] items)
        {
            if (target == null || items == null) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null || !prop.isArray) return;

            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WirePigUiControlEvent(
            GameObject controlGo,
            Component targetUdon,
            string eventFieldName,
            string eventName)
        {
            if (controlGo == null || targetUdon == null) return;
            Component pigComp = FindPigUiComponent(controlGo);
            if (pigComp == null) return;

            UnityEngine.Object backing = ResolveBackingUdon(targetUdon);
            SetField(pigComp, "targetBehaviour", backing);
            SetField(pigComp, eventFieldName, eventName);
        }

        public static Component FindPigUiComponent(GameObject go)
        {
            if (go == null) return null;
            Component[] comps = go.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c != null && c.GetType().Name.StartsWith("PigUi", StringComparison.Ordinal))
                {
                    return c;
                }
            }

            return null;
        }

        public static void WireOptionalPigUiAdapter(
            GameObject root,
            Component qualityUdon,
            Component fineUdon,
            WoterConsoleControlSlots s)
        {
            Component adapter = TryAddUdonBehaviour(root, PigUiAdapterTypeName);
            if (adapter == null) return;

            SetField(qualityUdon, "externalUiBridge", ResolveBackingUdon(adapter));
            SetField(adapter, "qualityController", qualityUdon);
            SetField(adapter, "fineControls", fineUdon);
            SetField(adapter, "performanceSlider", FindPigUiComponent(s.PerformanceSlider));
            SetField(adapter, "autoFpsSwitch", FindPigUiComponent(s.AutoFpsSwitch));
            SetField(adapter, "statusLedLabel", FindPigUiComponent(s.StatusLed));

            GameObject[] sw = { s.WaveMotionSwitch, s.DynamicWakesSwitch, s.ShadowsSwitch, s.ProjectorSwitch, s.FullMirrorSwitch };
            string[] swFields = { "waveMotionSwitch", "dynamicWakesSwitch", "shadowsSwitch", "projectorSwitch", "fullMirrorSwitch" };
            for (int i = 0; i < sw.Length; i++)
            {
                SetField(adapter, swFields[i], FindPigUiComponent(sw[i]));
                WirePigUiControlEvent(sw[i], adapter, "onToggleEvent", "OnFineSwitchChanged");
            }

            GameObject[] sl = { s.RippleSlider, s.ReflectionSlider, s.IorSlider, s.ViscositySlider };
            string[] slFields = { "rippleSlider", "reflectionSlider", "iorSlider", "viscositySlider" };
            for (int i = 0; i < sl.Length; i++)
            {
                SetField(adapter, slFields[i], FindPigUiComponent(sl[i]));
                WirePigUiControlEvent(sl[i], adapter, "onValueChangedEvent", "OnFineSliderChanged");
            }

            WirePigUiControlEvent(s.PerformanceSlider, adapter, "onValueChangedEvent", "OnPerformanceSliderChanged");
            WirePigUiControlEvent(s.AutoFpsSwitch, adapter, "onToggleEvent", "OnAutoFpsToggled");
            WirePigUiControlEvent(s.ResetButton, adapter, "customEventName", "OnResetPressed");
        }

        public static void BindSceneObjectTargets(GameObject controlInst, Transform showcaseRoot, GameObject projectorObj)
        {
            Transform fieldTf = showcaseRoot != null ? showcaseRoot.Find(WoterDynamicWaveDemoBuilder.WaveFieldObjectName) : null;
            WoterAdaptiveQualityController fallback = controlInst.GetComponent<WoterAdaptiveQualityController>();
            if (fallback != null && projectorObj != null)
            {
                SetField(fallback, "_projectorObject", projectorObj);
                if (fieldTf != null)
                {
                    SetField(fallback, "_dynamicWaveField", fieldTf.GetComponent<WoterDynamicWaveField>());
                    SetField(fallback, "_realtimeShadowMap", fieldTf.GetComponent<WoterRealtimeSunShadowMap>());
                }
            }

            Type fineType = Type.GetType(FineControlsTypeName);
            Component fineUdon = fineType != null ? controlInst.GetComponent(fineType) : null;
            if (fineUdon == null) return;
            if (projectorObj != null) SetObjectArray(fineUdon, "projectorObjects", new UnityEngine.Object[] { projectorObj });
            if (fieldTf != null) SetObjectArray(fineUdon, "dynamicWaveObjects", new UnityEngine.Object[] { fieldTf.gameObject });
        }
    }
}
