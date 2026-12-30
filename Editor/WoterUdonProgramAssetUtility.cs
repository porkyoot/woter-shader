using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Reflection-safe UdonSharpProgramAsset creator and proxy initializer so UdonSharpBehaviour
    /// components on prefabs always have a valid program asset and backing UdonBehaviour on Play.
    /// </summary>
    public static class WoterUdonProgramAssetUtility
    {
        public const string ProgramAssetTypeName = "UdonSharp.UdonSharpProgramAsset, UdonSharp.Editor";
        public const string ComponentExtensionsTypeName = "UdonSharpEditor.UdonSharpComponentExtensions, UdonSharp.Editor";
        public const string UdonBehaviourTypeName = "VRC.Udon.UdonBehaviour, VRC.Udon";

        public static UnityEngine.Object GetOrCreateProgramAsset(Type behaviourType)
        {
            if (behaviourType == null) return null;
            Type udonUtil = Type.GetType(WoterPigUiUdonBinder.UdonSharpEditorUtilTypeName);
            Type progType = Type.GetType(ProgramAssetTypeName);
            if (udonUtil == null || progType == null) return null;

            MethodInfo getProg = udonUtil.GetMethod("GetUdonSharpProgramAsset", new[] { typeof(Type) });
            UnityEngine.Object existing = getProg != null ? getProg.Invoke(null, new object[] { behaviourType }) as UnityEngine.Object : null;
            if (existing != null) return existing;

            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            string progFolder = pkgRoot + "/Udon/Programs";
            string assetPath = progFolder + "/" + behaviourType.Name + ".asset";
            existing = AssetDatabase.LoadAssetAtPath(assetPath, progType);
            if (existing != null) return existing;

            MonoScript script = FindMonoScript(behaviourType);
            if (script == null) return null;

            string diskDir = ResolveDiskPath(progFolder);
            if (!string.IsNullOrEmpty(diskDir) && !Directory.Exists(diskDir)) Directory.CreateDirectory(diskDir);

            ScriptableObject created = ScriptableObject.CreateInstance(progType);
            FieldInfo srcField = progType.GetField("sourceCsScript", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (srcField != null) srcField.SetValue(created, script);

            AssetDatabase.CreateAsset(created, assetPath);
            AssetDatabase.SaveAssets();
            TryCompileAllUdonPrograms(progType);
            return created;
        }

        private static void TryCompileAllUdonPrograms(Type progType)
        {
            MethodInfo clearCache = progType.GetMethod("ClearProgramAssetCache", BindingFlags.NonPublic | BindingFlags.Static);
            if (clearCache != null) clearCache.Invoke(null, null);

            MethodInfo compileAll = progType.GetMethod("CompileAllCsPrograms", BindingFlags.Public | BindingFlags.Static);
            if (compileAll != null) compileAll.Invoke(null, new object[] { true });

            Type compilerType = progType.Assembly.GetType("UdonSharp.Compiler.UdonSharpCompilerV1");
            MethodInfo waitMethod = compilerType != null
                ? compilerType.GetMethod("WaitForCompile", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                : null;
            if (waitMethod != null) waitMethod.Invoke(null, null);
        }

        public static Component AddValidUdonSharpComponent(GameObject target, Type behaviourType)
        {
            if (target == null || behaviourType == null) return null;
            Type extType = Type.GetType(ComponentExtensionsTypeName);
            if (extType == null) return null;

            UnityEngine.Object program = GetOrCreateProgramAsset(behaviourType);
            if (program == null) return null;

            MethodInfo addMethod = extType.GetMethod("AddUdonSharpComponent", new[] { typeof(GameObject), typeof(Type) });
            if (addMethod == null) return null;

            Component proxy = addMethod.Invoke(null, new object[] { target, behaviourType }) as Component;
            if (proxy == null) return null;

            UnityEngine.Object backing = WoterPigUiUdonBinder.ResolveBackingUdon(proxy);
            if (backing != null)
            {
                WoterPigUiUdonBinder.SetField(backing, "programSource", program);
                EditorUtility.SetDirty(backing);
            }

            EditorUtility.SetDirty(proxy);
            return proxy;
        }

        public static void SyncProxyToBackingUdon(Component proxy)
        {
            if (proxy == null) return;
            Type udonUtil = Type.GetType(WoterPigUiUdonBinder.UdonSharpEditorUtilTypeName);
            if (udonUtil == null) return;

            MethodInfo getProg = udonUtil.GetMethod("GetUdonSharpProgramAsset", new[] { typeof(Type) });
            object prog = getProg != null ? getProg.Invoke(null, new object[] { proxy.GetType() }) : null;
            PropertyInfo verProp = prog != null ? prog.GetType().GetProperty("CompiledVersion") : null;
            if (verProp == null || Convert.ToInt32(verProp.GetValue(prog)) <= 0) return;

            MethodInfo[] methods = udonUtil.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo m = methods[i];
                if (m.Name == "CopyProxyToUdon" && m.GetParameters().Length == 1)
                {
                    m.Invoke(null, new object[] { proxy });
                    return;
                }
            }
        }

        private static MonoScript FindMonoScript(Type behaviourType)
        {
            string[] guids = AssetDatabase.FindAssets(behaviourType.Name + " t:MonoScript");
            for (int i = 0; i < guids.Length; i++)
            {
                MonoScript ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (ms != null && ms.GetClass() == behaviourType) return ms;
            }

            return null;
        }

        private static string ResolveDiskPath(string assetPath)
        {
            UnityEditor.PackageManager.PackageInfo pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (pkg != null)
            {
                string prefix = "Packages/" + pkg.name + "/";
                if (assetPath.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return Path.Combine(pkg.resolvedPath, assetPath.Substring(prefix.Length));
                }
            }

            return Path.GetFullPath(assetPath);
        }
    }
}
