using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Configures water surface materials, scene water meshes, Box-Projected Reflection Probes,
    /// and VRChat's VRCMirrorReflection component across Probes (fastest) and FullMirror modes.
    /// </summary>
    public static class WoterVrcMirrorConfigurator
    {
        public const string ReflectionModeProp = "_ReflectionMode";
        public const string ProbesKeyword = "_REFLECTIONMODE_PROBES";
        public const string FullMirrorKeyword = "_REFLECTIONMODE_FULLMIRROR";
        public const string ProbeChildName = "WoterReflectionProbe";

        public static WoterReflectionMode GetReflectionMode(Material material)
        {
            if (material == null) return WoterReflectionMode.Probes;
            if (material.IsKeywordEnabled(FullMirrorKeyword)) return WoterReflectionMode.FullMirror;
            if (!material.HasProperty(ReflectionModeProp)) return WoterReflectionMode.Probes;
            return material.GetFloat(ReflectionModeProp) >= 0.5f
                ? WoterReflectionMode.FullMirror
                : WoterReflectionMode.Probes;
        }

        public static void SetReflectionMode(Material material, WoterReflectionMode mode)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Set Woter Reflection Mode");
            if (material.HasProperty(ReflectionModeProp))
            {
                material.SetFloat(ReflectionModeProp, (float)mode);
            }

            material.DisableKeyword(ProbesKeyword);
            material.DisableKeyword(FullMirrorKeyword);
            material.DisableKeyword("_REFLECTIONMODE_AVATARMIRRORANDPROBES");
            material.EnableKeyword(mode == WoterReflectionMode.FullMirror ? FullMirrorKeyword : ProbesKeyword);
            EditorUtility.SetDirty(material);
        }

        public static int ConfigureSceneWaterForMaterial(Material waterMaterial, WoterReflectionMode mode)
        {
            if (waterMaterial == null) return 0;
            SetReflectionMode(waterMaterial, mode);

            MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            int configured = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r != null && r.sharedMaterial == waterMaterial)
                {
                    ConfigureSingleWaterObject(r.gameObject, waterMaterial, mode);
                    configured++;
                }
            }

            return configured;
        }

        public static void ConfigureSingleWaterObject(
            GameObject waterObject,
            Material waterMaterial,
            WoterReflectionMode mode)
        {
            if (waterObject == null) return;
            Undo.RecordObject(waterObject, "Configure Woter Water Layer");
            waterObject.layer = PlanarReflectionMath.WaterLayer;
            Renderer r = waterObject.GetComponent<Renderer>();
            if (r != null) r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;

            if (mode == WoterReflectionMode.Probes)
            {
                Type existingMirror = ResolveVrcMirrorComponentType();
                Component comp = existingMirror != null ? waterObject.GetComponent(existingMirror) : null;
                if (comp != null) Undo.DestroyObjectImmediate(comp);
                EnsureBoxProjectedProbe(waterObject);
                return;
            }

            ConvertPlaneToHorizontalMirrorQuad(waterObject);
            TryConfigureVrcMirrorComponent(waterObject, waterMaterial);
        }

        public static bool ConvertPlaneToHorizontalMirrorQuad(GameObject waterObject)
        {
            if (waterObject == null) return false;
            MeshFilter mf = waterObject.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.name != "Plane") return false;

            Mesh quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (quadMesh == null) return false;

            Undo.RecordObject(mf, "Convert Water Plane to 2-Tri Mirror Quad");
            Undo.RecordObject(waterObject.transform, "Align Horizontal Mirror Quad");

            Vector3 oldScale = waterObject.transform.localScale;
            mf.sharedMesh = quadMesh;
            waterObject.transform.localRotation = waterObject.transform.localRotation * Quaternion.Euler(90.0f, 0.0f, 0.0f);
            waterObject.transform.localScale = new Vector3(oldScale.x * 10.0f, oldScale.z * 10.0f, 1.0f);
            return true;
        }

        public static ReflectionProbe EnsureBoxProjectedProbe(GameObject waterObject)
        {
            if (waterObject == null) return null;
            Renderer waterRenderer = waterObject.GetComponent<Renderer>();
            Bounds b = waterRenderer != null
                ? waterRenderer.bounds
                : new Bounds(waterObject.transform.position, new Vector3(40.0f, 1.0f, 40.0f));

            Transform parent = waterObject.transform.parent;
            Transform existing = parent != null ? parent.Find(ProbeChildName) : null;
            if (existing == null)
            {
                GameObject found = GameObject.Find(ProbeChildName);
                if (found != null) existing = found.transform;
            }

            GameObject probeGo = existing != null ? existing.gameObject : new GameObject(ProbeChildName);
            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(probeGo, "Create Woter Reflection Probe");
                if (parent != null) probeGo.transform.SetParent(parent, worldPositionStays: true);
            }

            probeGo.transform.position = new Vector3(b.center.x, b.center.y + 0.35f, b.center.z);
            ReflectionProbe probe = probeGo.GetComponent<ReflectionProbe>();
            if (probe == null) probe = Undo.AddComponent<ReflectionProbe>(probeGo);

            Undo.RecordObject(probe, "Configure Woter Reflection Probe");
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.cullingMask = PlanarReflectionMath.ComputeFullMirrorLayerMask() & ~PlanarReflectionMath.ComputeAvatarOnlyLayerMask();
            probe.size = new Vector3(
                Mathf.Clamp(b.size.x, 18.0f, 34.0f),
                16.0f,
                Mathf.Clamp(b.size.z, 18.0f, 34.0f));
            probe.center = new Vector3(0.0f, 4.5f, 0.0f);
            return probe;
        }

        public static Type ResolveVrcMirrorComponentType()
        {
            Type sdk3 = Type.GetType("VRC.SDK3.Components.VRCMirrorReflection, VRCSDK3");
            return sdk3 != null ? sdk3 : Type.GetType("VRC.SDKBase.VRC_MirrorReflection, VRCSDKBase");
        }

        private static bool TryConfigureVrcMirrorComponent(GameObject waterObject, Material waterMaterial)
        {
            Type mirrorType = ResolveVrcMirrorComponentType();
            if (mirrorType == null) return false;

            Component comp = waterObject.GetComponent(mirrorType);
            if (comp == null) comp = Undo.AddComponent(waterObject, mirrorType);

            ApplyMirrorSerializedDefaults(new SerializedObject(comp), waterMaterial);
            Renderer r = waterObject.GetComponent<Renderer>();
            if (r != null && waterMaterial != null) r.sharedMaterial = waterMaterial;
            EditorUtility.SetDirty(comp);
            return true;
        }

        private static void ApplyMirrorSerializedDefaults(SerializedObject so, Material waterMaterial)
        {
            SerializedProperty disableLights = so.FindProperty("m_DisablePixelLights");
            if (disableLights != null) disableLights.boolValue = true;
            SerializedProperty turnOffOcc = so.FindProperty("TurnOffMirrorOcclusion");
            if (turnOffOcc != null) turnOffOcc.boolValue = false;
            SerializedProperty layers = so.FindProperty("m_ReflectLayers");
            if (layers != null) layers.intValue = PlanarReflectionMath.ComputeFullMirrorLayerMask();
            SerializedProperty customShader = so.FindProperty("customShader");
            if (customShader != null && waterMaterial != null) customShader.objectReferenceValue = waterMaterial.shader;
            SerializedProperty clearFlags = so.FindProperty("cameraClearFlags");
            if (clearFlags != null && clearFlags.propertyType == SerializedPropertyType.Enum) clearFlags.enumValueIndex = 0;
            so.ApplyModifiedProperties();
        }
    }
}
