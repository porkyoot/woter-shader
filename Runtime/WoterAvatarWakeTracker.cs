using UnityEngine;

namespace Is.Pig.WoterShoder
{
    public struct WakeDomainSnapshot
    {
        public Vector4 PackedBounds;
        public float WaterSurfaceY;
    }

    /// <summary>
    /// Automatically generates connected water wakes for the local player camera and any avatars
    /// (SkinnedMeshRenderer rigs / VRChat Player layers) wading or swimming inside a WoterDynamicWaveField.
    /// Zero per-frame allocations; lazy 2.5s avatar discovery with zero AnimationModule dependency.
    /// </summary>
    public sealed class WoterAvatarWakeTracker : MonoBehaviour
    {
        private const int MaxTrackedAvatars = 6;
        private const float RescanIntervalSeconds = 2.5f;

        [Header("Avatar & Player Wake Coupling")]
        [SerializeField] private float _avatarRadiusMeters = 0.42f;
        [SerializeField] private float _avatarWakeStrength = 0.26f;
        [SerializeField] private float _avatarBowBias = 1.30f;
        [SerializeField] private float _playerStandingHeight = 2.05f;
        [SerializeField] private float _minMoveMeters = 0.006f;

        private WoterDynamicWaveField _waveField;
        private Transform _playerCameraTransform;
        private Vector3 _lastCamPos;
        private bool _hasLastCamPos;

        private readonly Transform[] _avatarTransforms = new Transform[MaxTrackedAvatars];
        private readonly Vector3[] _lastAvatarPos = new Vector3[MaxTrackedAvatars];
        private int _trackedAvatarCount;
        private float _rescanTimer;

        public bool TryBuildBodyWakeSegment(
            Vector3 prevPos,
            Vector3 currPos,
            WakeDomainSnapshot domain,
            out SweptWakeSegment segment)
        {
            segment = default;
            if (currPos.y < domain.WaterSurfaceY - 0.55f || currPos.y > domain.WaterSurfaceY + _playerStandingHeight)
            {
                return false;
            }

            Vector2 deltaXz = new Vector2(currPos.x - prevPos.x, currPos.z - prevPos.z);
            float moved = deltaXz.magnitude;
            if (moved < _minMoveMeters) return false;

            float avgInvSize = 0.5f * (domain.PackedBounds.z + domain.PackedBounds.w);
            float speedFactor = Mathf.Clamp01(moved * 4.5f + 0.30f);

            segment = new SweptWakeSegment
            {
                PrevUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(prevPos.x, prevPos.z), domain.PackedBounds),
                CurrUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(currPos.x, currPos.z), domain.PackedBounds),
                RadiusUv = Mathf.Clamp(_avatarRadiusMeters * avgInvSize, 0.012f, 0.14f),
                Strength = _avatarWakeStrength * speedFactor,
                BowBias = _avatarBowBias
            };

            return DynamicWaveSimulationCore.IsSegmentInsidePool(segment);
        }

        public void RefreshTrackedBodies()
        {
            Camera mainCam = Camera.main;
            _playerCameraTransform = mainCam != null ? mainCam.transform : null;

            _trackedAvatarCount = 0;
            SkinnedMeshRenderer[] skinned = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < skinned.Length && _trackedAvatarCount < MaxTrackedAvatars; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (smr == null || !smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                Transform target = smr.rootBone != null ? smr.rootBone : smr.transform;
                if (AlreadyTracked(target)) continue;
                _avatarTransforms[_trackedAvatarCount] = target;
                _lastAvatarPos[_trackedAvatarCount] = target.position;
                _trackedAvatarCount++;
            }
        }

        private bool AlreadyTracked(Transform candidate)
        {
            for (int i = 0; i < _trackedAvatarCount; i++)
            {
                if (_avatarTransforms[i] == candidate) return true;
            }

            return false;
        }

        private void OnEnable()
        {
            _waveField = GetComponent<WoterDynamicWaveField>();
            _hasLastCamPos = false;
            _rescanTimer = 0.0f;
            if (Application.isPlaying) RefreshTrackedBodies();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            WoterDynamicWaveField field = _waveField != null ? _waveField : WoterDynamicWaveField.ActiveField;
            if (field == null) return;

            WakeDomainSnapshot domain = new WakeDomainSnapshot
            {
                PackedBounds = field.PackedBounds,
                WaterSurfaceY = field.WaterSurfaceY
            };

            SampleLocalPlayer(field, domain);

            _rescanTimer += Time.deltaTime;
            if (_rescanTimer >= RescanIntervalSeconds)
            {
                _rescanTimer = 0.0f;
                RefreshTrackedBodies();
            }

            for (int i = 0; i < _trackedAvatarCount; i++)
            {
                Transform target = _avatarTransforms[i];
                if (target == null) continue;
                Vector3 curr = target.position;
                if (TryBuildBodyWakeSegment(_lastAvatarPos[i], curr, domain, out SweptWakeSegment seg))
                {
                    field.QueueWakeSegment(seg);
                }

                _lastAvatarPos[i] = curr;
            }
        }

        private void SampleLocalPlayer(WoterDynamicWaveField field, WakeDomainSnapshot domain)
        {
            if (_playerCameraTransform == null) return;
            Vector3 curr = _playerCameraTransform.position;
            if (!_hasLastCamPos)
            {
                _lastCamPos = curr;
                _hasLastCamPos = true;
                return;
            }

            if (TryBuildBodyWakeSegment(_lastCamPos, curr, domain, out SweptWakeSegment seg))
            {
                field.QueueWakeSegment(seg);
            }

            _lastCamPos = curr;
        }
    }
}
