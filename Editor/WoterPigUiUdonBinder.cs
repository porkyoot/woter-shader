using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Reflection-based binder connecting PiGUI controls (PigUiSlider, PigUiSwitch, PigUiButton,
    /// PigUiLedLabel, PigUiLabel) to UdonSharp WoterPigUiQualityController and WoterPigUiFineControls
    /// without requiring hard compile-time VRCSDK/PiGUI dependencies in non-VRChat projects.
    /// </summary>
    public static class WoterPigUiUdonBinder
    {
        public const string QualityControllerTypeName = "Is.Pig.WoterShoder.Udon.WoterPigUiQualityController, Is.Pig.WoterShoder.Udon";
        public const string FineControlsTypeName = "Is.Pig.WoterShoder.Udon.WoterPigUiFineControls, Is.Pig.WoterShoder.Udon";
        public const string UdonSharpEditorUtilTypeName = "UdonSharpEditor.UdonSharpEditorUtility, UdonSharp.Editor";

        public static bool IsPigUiAndUdonAvailable()
        {
            return Type.GetType(QualityControllerTypeName) != null
                && Type.GetType(FineControlsTypeName) != null;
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
            object backing = getBacking.Invoke(null, new object[] { udonSharpBehaviour });
            return backing as UnityEngine.Object;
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
    }
}
