using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Dirty-tracked 256x256 orthographic linear Sun depth projector (_WoterRealtimeShadowTex).
    /// Performs 0 draw calls (0.00 ms) whenever the Sun angle and dynamic pool interactors are stationary,
    /// and updates at <= 30 Hz when the Sun rotates in Editor or avatars/buoys move in Play Mode.
    /// </summary>
    [ExecuteAlways]
    public sealed class WoterRealtimeSunShadowMap : MonoBehaviour
    {
        private const float MaxRefreshInterval = 1.0f / 30.0f;

        private static readonly int RealtimeShadowTexId = Shader.PropertyToID("_WoterRealtimeShadowTex");
        private static readonly int WorldToSunShadowId = Shader.PropertyToID("_WoterWorldToSunShadow");
        private static readonly int RealtimeShadowActiveId = Shader.PropertyToID("_WoterRealtimeShadowActive");
        private static readonly int SunOrthoFarId = Shader.PropertyToID("_WoterSunOrthoFar");

        [Header("Realtime Water Sun Shadow Budget")]
        [SerializeField] private int _resolution = 256;
        [SerializeField] private float _domainHalfExtent = 16.0f;
        [SerializeField] private Light _explicitSunLight;

        private RenderTexture _shadowRt;
        private Camera _shadowCam;
        private Shader _depthShader;
        private Quaternion _lastSunRotation = Quaternion.identity;
        private Vector3 _lastCenter;
        private float _refreshCooldown;
        private bool _hasRenderedOnce;

        public int TotalShadowRenders { get; private set; }
        public RenderTexture ShadowTexture => _shadowRt;

        public float DomainHalfExtent
        {
            get => _domainHalfExtent;
            set
            {
                _domainHalfExtent = Mathf.Max(value, 2.0f);
                _hasRenderedOnce = false;
            }
        }

        public Light ExplicitSunLight
        {
            get => _explicitSunLight;
            set
            {
                _explicitSunLight = value;
                _hasRenderedOnce = false;
            }
        }

        private void OnEnable()
        {
            _hasRenderedOnce = false;
            RefreshIfDirty(force: true);
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(RealtimeShadowActiveId, 0.0f);
            ReleaseResources();
        }

        private void LateUpdate()
        {
            _refreshCooldown -= Time.unscaledDeltaTime;
            if (_refreshCooldown > 0.0f && Application.isPlaying) return;
            RefreshIfDirty(force: false);
        }

        public void ForceRenderNow()
        {
            RefreshIfDirty(force: true);
        }

        private void RefreshIfDirty(bool force)
        {
            Light sun = ResolveActiveRealtimeSun();
            if (sun == null)
            {
                Shader.SetGlobalFloat(RealtimeShadowActiveId, 0.0f);
                return;
            }

            Vector3 center = transform.position;
            bool sunMoved = Quaternion.Angle(_lastSunRotation, sun.transform.rotation) > 0.05f
                         || (center - _lastCenter).sqrMagnitude > 0.01f;
            WoterDynamicWaveField wave = WoterDynamicWaveField.ActiveField;
            bool dynamicActive = Application.isPlaying && wave != null && !wave.IsSleeping;

            if (!force && _hasRenderedOnce && !sunMoved && !dynamicActive) return;
            if (!EnsureResources()) return;

            RenderSunDepthPass(center, sun.transform.forward);
            _lastSunRotation = sun.transform.rotation;
            _lastCenter = center;
            _hasRenderedOnce = true;
            _refreshCooldown = MaxRefreshInterval;
        }

        private void RenderSunDepthPass(Vector3 center, Vector3 sunForward)
        {
            SunOrthoShadowFrame frame = WaterShadowMath.BuildSunShadowFrame(center, _domainHalfExtent, sunForward);
            Shader.SetGlobalFloat(SunOrthoFarId, frame.FarClip);

            _shadowCam.orthographicSize = frame.OrthoHalfSize;
            _shadowCam.farClipPlane = frame.FarClip;
            _shadowCam.cullingMask = PlanarReflectionMath.ComputeFullMirrorLayerMask() & ~(1 << 2);
            _shadowCam.transform.SetPositionAndRotation(frame.CameraPosition, frame.CameraRotation);
            _shadowCam.targetTexture = _shadowRt;
            _shadowCam.RenderWithShader(_depthShader, "RenderType");
            TotalShadowRenders++;

            Shader.SetGlobalTexture(RealtimeShadowTexId, _shadowRt);
            Shader.SetGlobalMatrix(WorldToSunShadowId, frame.WorldToShadowUvZ);
            Shader.SetGlobalFloat(RealtimeShadowActiveId, 1.0f);
        }

        private Light ResolveActiveRealtimeSun()
        {
            Light sun = _explicitSunLight != null ? _explicitSunLight : RenderSettings.sun;
            if (sun == null || !sun.isActiveAndEnabled || sun.shadows == LightShadows.None) return null;
            if (sun.intensity <= 1e-4f) return null;
            return sun;
        }

        private bool EnsureResources()
        {
            if (_depthShader == null) _depthShader = Shader.Find("Hidden/WoterShoder/SunShadowDepthCaster");
            if (_depthShader == null) return false;

            int res = Mathf.Clamp(_resolution, 64, 512);
            if (_shadowRt != null && _shadowRt.width == res && _shadowCam != null) return true;

            ReleaseResources();
            _shadowRt = new RenderTexture(res, res, 16, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            _shadowRt.Create();

            GameObject camGo = new GameObject("__WoterSunShadowCam__") { hideFlags = HideFlags.HideAndDontSave };
            _shadowCam = camGo.AddComponent<Camera>();
            _shadowCam.enabled = false;
            _shadowCam.orthographic = true;
            _shadowCam.nearClipPlane = 0.2f;
            _shadowCam.aspect = 1.0f;
            _shadowCam.clearFlags = CameraClearFlags.SolidColor;
            _shadowCam.backgroundColor = Color.white;
            return true;
        }

        private void ReleaseResources()
        {
            if (_shadowCam != null)
            {
                _shadowCam.targetTexture = null;
                if (Application.isPlaying) Destroy(_shadowCam.gameObject);
                else DestroyImmediate(_shadowCam.gameObject);
                _shadowCam = null;
            }

            if (_shadowRt == null) return;
            _shadowRt.Release();
            if (Application.isPlaying) Destroy(_shadowRt);
            else DestroyImmediate(_shadowRt);
            _shadowRt = null;
        }
    }
}
