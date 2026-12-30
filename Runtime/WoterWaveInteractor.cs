using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Lightweight wake emitter placed on any moving buoy, boat, prop, or player tracker.
    /// Reports continuous swept segments (prevPos -> currPos) to WoterDynamicWaveField
    /// so fast motion always creates a connected leading bow wave with zero disconnected rings.
    /// </summary>
    public sealed class WoterWaveInteractor : MonoBehaviour
    {
        [Header("Wake Footprint & Bow Wave")]
        [SerializeField] private float _hullRadiusMeters = 0.45f;
        [SerializeField] private float _wakeStrength = 0.24f;
        [SerializeField] private float _bowWaveBias = 1.35f;
        [SerializeField] private float _waterlineBandMeters = 1.25f;
        [SerializeField] private float _minMoveMeters = 0.004f;

        [Header("Optional Demo Patrol (0 = External Motion Only)")]
        [SerializeField] private float _demoOrbitAngularSpeed;
        [SerializeField] private Vector3 _orbitCenter;
        [SerializeField] private float _demoOrbitRadiusX = 3.2f;
        [SerializeField] private float _demoOrbitRadiusZ = 2.4f;

        private Vector3 _lastWorldPos;
        private float _orbitPhase;
        private bool _hasLastPos;

        public float HullRadiusMeters
        {
            get => _hullRadiusMeters;
            set => _hullRadiusMeters = Mathf.Max(value, 0.05f);
        }

        public float WakeStrength
        {
            get => _wakeStrength;
            set => _wakeStrength = Mathf.Clamp(value, 0.0f, 2.0f);
        }

        public float BowWaveBias
        {
            get => _bowWaveBias;
            set => _bowWaveBias = Mathf.Clamp(value, 0.0f, 2.0f);
        }

        public void ConfigureDemoOrbit(Vector3 center, float radiusX, float radiusZ, float angularSpeed)
        {
            _orbitCenter = center;
            _demoOrbitRadiusX = Mathf.Max(radiusX, 0.1f);
            _demoOrbitRadiusZ = Mathf.Max(radiusZ, 0.1f);
            _demoOrbitAngularSpeed = angularSpeed;
            _orbitPhase = 0.0f;
            transform.position = center + new Vector3(_demoOrbitRadiusX, 0.0f, 0.0f);
            ResetTracking(transform.position);
        }

        public void ResetTracking(Vector3 worldPos)
        {
            _lastWorldPos = worldPos;
            _hasLastPos = true;
        }

        public bool TrySampleWakeSegment(Vector4 packedBounds, float waterSurfaceY, out SweptWakeSegment segment)
        {
            segment = default;
            Vector3 curr = transform.position;
            if (!_hasLastPos)
            {
                ResetTracking(curr);
                return false;
            }

            Vector3 prev = _lastWorldPos;
            _lastWorldPos = curr;

            if (Mathf.Abs(curr.y - waterSurfaceY) > _waterlineBandMeters) return false;
            Vector2 deltaXz = new Vector2(curr.x - prev.x, curr.z - prev.z);
            float moved = deltaXz.magnitude;
            if (moved < _minMoveMeters) return false;

            float avgInvSize = 0.5f * (packedBounds.z + packedBounds.w);
            float speedFactor = Mathf.Clamp01(moved * 5.0f + 0.35f);

            segment = new SweptWakeSegment
            {
                PrevUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(prev.x, prev.z), packedBounds),
                CurrUv = DynamicWaveSimulationCore.WorldXzToPoolUv(new Vector2(curr.x, curr.z), packedBounds),
                RadiusUv = Mathf.Clamp(_hullRadiusMeters * avgInvSize, 0.012f, 0.16f),
                Strength = _wakeStrength * speedFactor,
                BowBias = _bowWaveBias
            };

            return DynamicWaveSimulationCore.IsSegmentInsidePool(segment);
        }

        private void OnEnable()
        {
            if (_orbitCenter.sqrMagnitude < 1e-6f) _orbitCenter = transform.position;
            ResetTracking(transform.position);
        }

        private void LateUpdate()
        {
            if (_demoOrbitAngularSpeed > 1e-4f)
            {
                _orbitPhase += _demoOrbitAngularSpeed * Time.deltaTime;
                transform.position = _orbitCenter + new Vector3(
                    Mathf.Cos(_orbitPhase) * _demoOrbitRadiusX,
                    0.0f,
                    Mathf.Sin(_orbitPhase * 2.0f) * _demoOrbitRadiusZ * 0.5f);
            }

            WoterDynamicWaveField field = WoterDynamicWaveField.ActiveField;
            if (field == null) return;

            if (TrySampleWakeSegment(field.PackedBounds, field.WaterSurfaceY, out SweptWakeSegment seg))
            {
                field.QueueWakeSegment(seg);
            }
        }
    }
}
