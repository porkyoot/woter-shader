using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Creates, loads, and applies WoterControlSkinProfile themes to any WoterShoder PiGUI Control Console,
    /// enabling 1-click reskinning of chassis materials, switch/LED accent colors, and icon tints.
    /// </summary>
    public static class WoterPigUiSkinUtility
    {
        public const string DefaultSkinFileName = "WoterControlSkin_Default.asset";

        [MenuItem("Tools/WoterShoder/Apply Default Skin Profile to Selected Console")]
        public static void ApplyDefaultSkinToSelectionMenu()
        {
            GameObject active = Selection.activeGameObject;
            if (active == null) return;
            WoterControlSkinProfile skin = LoadOrCreateDefaultSkin(WoterPrefabBuilder.ResolvePackageAssetRoot());
            ApplySkinToConsole(active, skin);
        }

        public static GameObject SaveControlPrefab(string prefabPath, string rootName, Action<GameObject> buildContents)
        {
            GameObject root = new GameObject(rootName);
            try
            {
                buildContents(root);
                string dir = Path.GetDirectoryName(prefabPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool ok);
                if (!ok || saved == null)
                {
                    throw new InvalidOperationException("Failed to save control prefab at " + prefabPath);
                }

                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        public static WoterControlSkinProfile LoadOrCreateDefaultSkin(string pkgRoot)
        {
            string assetPath = pkgRoot + "/Materials/" + DefaultSkinFileName;
            WoterControlSkinProfile existing = AssetDatabase.LoadAssetAtPath<WoterControlSkinProfile>(assetPath);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            WoterControlSkinProfile created = ScriptableObject.CreateInstance<WoterControlSkinProfile>();
            created.name = "WoterControlSkin_Default";
            AssetDatabase.CreateAsset(created, assetPath);
            EditorUtility.SetDirty(created);
            return created;
        }

        public static int ApplySkinToConsole(GameObject consoleRoot, WoterControlSkinProfile skin)
        {
            if (consoleRoot == null || skin == null) return 0;
            int touched = 0;

            Renderer[] renderers = consoleRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (TryApplyMaterialSlot(renderers[i], skin)) touched++;
            }

            Component[] allComps = consoleRoot.GetComponentsInChildren<Component>(includeInactive: true);
            for (int i = 0; i < allComps.Length; i++)
            {
                if (TryApplyPigUiComponentColors(allComps[i], skin)) touched++;
            }

            return touched;
        }

        private static bool TryApplyMaterialSlot(Renderer rend, WoterControlSkinProfile skin)
        {
            if (rend == null) return false;
            string n = rend.gameObject.name;
            Material overrideMat = null;
            if (n.IndexOf("Chassis", StringComparison.OrdinalIgnoreCase) >= 0) overrideMat = skin.ChassisMaterial;
            else if (n.IndexOf("Pad", StringComparison.OrdinalIgnoreCase) >= 0) overrideMat = skin.PadMaterial;
            else if (n.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0) overrideMat = skin.TrimNeonMaterial;

            if (overrideMat == null) return false;
            Undo.RecordObject(rend, "Apply Woter Console Skin Material");
            rend.sharedMaterial = overrideMat;
            EditorUtility.SetDirty(rend);
            return true;
        }

        private static bool TryApplyPigUiComponentColors(Component comp, WoterControlSkinProfile skin)
        {
            if (comp == null) return false;
            string typeName = comp.GetType().Name;
            if (typeName == "PigUiSwitch")
            {
                SerializedObject so = new SerializedObject(comp);
                SetColorProp(so, "offColor", skin.SwitchOffColor);
                SetColorProp(so, "onColor", skin.SwitchOnColor);
                so.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }

            if (typeName == "PigUiLabel")
            {
                SerializedObject so = new SerializedObject(comp);
                SetColorProp(so, "iconColor", skin.BadgeIconTint);
                so.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }

            return false;
        }

        private static void SetColorProp(SerializedObject so, string propName, Color value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Color) prop.colorValue = value;
        }
    }
}
