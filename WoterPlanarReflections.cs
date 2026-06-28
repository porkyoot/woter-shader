using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// WoterPlanarReflections — Automatically handles mirrored camera rendering
/// for high-fidelity real-time water reflections in Play Mode and Edit Mode.
/// 
/// Attach this script to your Water Plane GameObject.
/// </summary>
[ExecuteInEditMode]
public class WoterPlanarReflections : MonoBehaviour
{
    [Header("Reflection Settings")]
    [Range(0.1f, 1f)]
    [Tooltip("Render Texture resolution multiplier relative to screen size.")]
    [SerializeField] float resolutionScale = 0.5f;

    [Tooltip("What layers should reflect in the water.")]
    [SerializeField] LayerMask reflectionMask = -1;

    [Tooltip("Small clip offset to prevent clipping artifacts at the water line.")]
    [SerializeField] float clipPlaneOffset = 0.07f;

    [Header("Debug Instrumentation")]
    [Tooltip("Enable console logs to trace reflection rendering in Play Mode.")]
    [SerializeField] bool enableLogging = true;

    // Cache cameras per rendering source
    private Dictionary<Camera, Camera> reflectionCameras = new Dictionary<Camera, Camera>();
    private RenderTexture leftRT;
    private RenderTexture rightRT;
    private int oldWidth;
    private int oldHeight;

    private static bool isRendering;

    void Start()
    {
        if (enableLogging && Application.isPlaying)
        {
            Debug.Log("<color=cyan>[WoterPlanarReflections]</color> Initialized on " + gameObject.name);
        }
    }

    void OnDisable()
    {
        Cleanup();
    }

    void OnDestroy()
    {
        Cleanup();
    }

    void Cleanup()
    {
        if (enableLogging && Application.isPlaying)
        {
            Debug.Log("<color=cyan>[WoterPlanarReflections]</color> Cleaning up RenderTextures and cameras.");
        }

        if (leftRT) { DestroyImmediate(leftRT); leftRT = null; }
        if (rightRT) { DestroyImmediate(rightRT); rightRT = null; }
        foreach (var cam in reflectionCameras.Values)
        {
            if (cam) DestroyImmediate(cam.gameObject);
        }
        reflectionCameras.Clear();
    }

    // Called automatically by Unity right before rendering this mesh
    public void OnWillRenderObject()
    {
        var rend = GetComponent<Renderer>();
        if (!rend || !rend.sharedMaterial) return;

        Camera currentCamera = Camera.current;
        if (!currentCamera) return;

        // Exclude mirror cameras, reflection probes, and our own reflection cameras to prevent recursive loops and pipeline breaks
        string camName = currentCamera.name;
        if (camName.Contains("Mirror") || 
            camName.Contains("ReflCam") || 
            camName.Contains("Reflection") || 
            currentCamera.cameraType == CameraType.Reflection)
        {
            return;
        }

        // Prevent recursive rendering loops
        if (isRendering) return;
        isRendering = true;

        // Calculate target dimensions
        int targetWidth = (int)(currentCamera.pixelWidth * resolutionScale);
        int targetHeight = (int)(currentCamera.pixelHeight * resolutionScale);
        
        // Clamp minimum size to prevent errors
        targetWidth = Mathf.Max(targetWidth, 32);
        targetHeight = Mathf.Max(targetHeight, 32);

        // Recreate RenderTextures if resolution changed
        if (leftRT == null || rightRT == null || oldWidth != targetWidth || oldHeight != targetHeight)
        {
            if (leftRT) DestroyImmediate(leftRT);
            if (rightRT) DestroyImmediate(rightRT);

            leftRT = new RenderTexture(targetWidth, targetHeight, 16);
            leftRT.hideFlags = HideFlags.DontSave;
            rightRT = new RenderTexture(targetWidth, targetHeight, 16);
            rightRT.hideFlags = HideFlags.DontSave;

            oldWidth = targetWidth;
            oldHeight = targetHeight;

            if (enableLogging && Application.isPlaying)
            {
                Debug.Log($"<color=cyan>[WoterPlanarReflections]</color> Created RenderTextures with resolution: {targetWidth}x{targetHeight}");
            }
        }

        // Retrieve or create reflection camera helper
        Camera reflectionCamera;
        if (!reflectionCameras.TryGetValue(currentCamera, out reflectionCamera) || !reflectionCamera)
        {
            GameObject go = new GameObject("ReflCam_" + currentCamera.name + "_" + currentCamera.GetInstanceID(), typeof(Camera));
            reflectionCamera = go.GetComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.transform.position = transform.position;
            reflectionCamera.transform.rotation = transform.rotation;
            go.hideFlags = HideFlags.HideAndDontSave;
            reflectionCameras[currentCamera] = reflectionCamera;

            if (enableLogging && Application.isPlaying)
            {
                Debug.Log("<color=cyan>[WoterPlanarReflections]</color> Created reflection camera helper for camera: " + currentCamera.name);
            }
        }

        // Synchronize reflection camera settings
        reflectionCamera.clearFlags = CameraClearFlags.Skybox;
        reflectionCamera.backgroundColor = currentCamera.backgroundColor;
        reflectionCamera.farClipPlane = currentCamera.farClipPlane;
        reflectionCamera.nearClipPlane = currentCamera.nearClipPlane;
        reflectionCamera.orthographic = currentCamera.orthographic;
        reflectionCamera.fieldOfView = currentCamera.fieldOfView;
        reflectionCamera.aspect = currentCamera.aspect;
        reflectionCamera.orthographicSize = currentCamera.orthographicSize;
        reflectionCamera.renderingPath = currentCamera.renderingPath;
        reflectionCamera.useOcclusionCulling = false; // Prevent static world objects from being culled due to main camera culling databases
        
        // Force cull VRChat's MirrorReflection layer (Layer 18) to prevent reflection cameras from hijacking VRChat mirrors
        reflectionCamera.cullingMask = reflectionMask & ~(1 << 18);

        // Detect current eye for VR Single-Pass Stereo
        bool isRightEye = (currentCamera.stereoActiveEye == Camera.MonoOrStereoscopicEye.Right);
        RenderTexture targetRT = isRightEye ? rightRT : leftRT;
        reflectionCamera.targetTexture = targetRT;

        if (enableLogging && Application.isPlaying)
        {
            // Throttled logging to avoid spamming the console
            if (Time.frameCount % 120 == 0)
            {
                Debug.Log($"<color=cyan>[WoterPlanarReflections]</color> Rendering reflection for eye: {(isRightEye ? "Right" : "Left")} on camera {currentCamera.name}");
            }
        }

        // Calculate mirror matrix
        Vector3 pos = transform.position;
        Vector3 normal = transform.up;
        float d = -Vector3.Dot(normal, pos) - clipPlaneOffset;
        Vector4 reflectionPlane = new Vector4(normal.x, normal.y, normal.z, d);

        Matrix4x4 reflectionMatrix = CalculateReflectionMatrix(reflectionPlane);
        reflectionCamera.worldToCameraMatrix = currentCamera.worldToCameraMatrix * reflectionMatrix;

        // Oblique projection clipping matrix (cuts off geometry below the water plane)
        Vector4 clipPlane = CameraSpacePlane(reflectionCamera, pos, normal, 1.0f);
        reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(clipPlane);

        // Synchronize mirror transforms
        reflectionCamera.transform.position = reflectionMatrix.MultiplyPoint(currentCamera.transform.position);
        Vector3 lookat = reflectionMatrix.MultiplyVector(currentCamera.transform.forward);
        Vector3 up = reflectionMatrix.MultiplyVector(currentCamera.transform.up);
        reflectionCamera.transform.rotation = Quaternion.LookRotation(lookat, up);

        // Render the scene from reflection view
        reflectionCamera.Render();

        // Feed textures directly to the material
        Material mat = rend.sharedMaterial;
        mat.SetTexture("_LeftReflectionTex", leftRT);
        mat.SetTexture("_RightReflectionTex", rightRT);

        isRendering = false;
    }

    private Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
    {
        Matrix4x4 reflectionMat = Matrix4x4.zero;
        reflectionMat.m00 = (1F - 2F * plane[0] * plane[0]);
        reflectionMat.m01 = (-2F * plane[0] * plane[1]);
        reflectionMat.m02 = (-2F * plane[0] * plane[2]);
        reflectionMat.m03 = (-2F * plane[3] * plane[0]);

        reflectionMat.m10 = (-2F * plane[1] * plane[0]);
        reflectionMat.m11 = (1F - 2F * plane[1] * plane[1]);
        reflectionMat.m12 = (-2F * plane[1] * plane[2]);
        reflectionMat.m13 = (-2F * plane[3] * plane[1]);

        reflectionMat.m20 = (-2F * plane[2] * plane[0]);
        reflectionMat.m21 = (-2F * plane[2] * plane[1]);
        reflectionMat.m22 = (1F - 2F * plane[2] * plane[2]);
        reflectionMat.m23 = (-2F * plane[3] * plane[2]);

        reflectionMat.m30 = 0F;
        reflectionMat.m31 = 0F;
        reflectionMat.m32 = 0F;
        reflectionMat.m33 = 1F;
        return reflectionMat;
    }

    private Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
    {
        Vector3 offsetPos = pos + normal * clipPlaneOffset;
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cpos = m.MultiplyPoint(offsetPos);
        Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }
}
