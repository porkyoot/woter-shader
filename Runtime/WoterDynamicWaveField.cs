using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Ultra-economical GPU ping-pong 2D wave simulation driver (96x96 RGHalf state + ARGBHalf unified LUT, 30 Hz max).
    /// Coalesces high-FPS motion into continuous swept segments, feeds _WoterDynamicLut as the single source of truth
    /// for Surface, Underwater Floor, and Ceiling Projector, and auto-sleeps at 0.00 ms GPU cost when calm.
    /// </summary>
    [ExecuteAlways]
    public sealed class WoterDynamicWaveField : MonoBehaviour
    {
        public const int MaxWakeSegments = 8;
        public const float FixedStepSeconds = 1.0f / 30.0f;

        private static readonly int GlobalLutId = Shader.PropertyToID("_WoterDynamicLut");
        private static readonly int GlobalBoundsId = Shader.PropertyToID("_WoterDynamicBounds");
        private static readonly int GlobalFadeId = Shader.PropertyToID("_WoterDynamicFade");

        public static WoterDynamicWaveField ActiveField { get; private set; }

        [Header("Simulation Domain & Performance Budget")]
        [SerializeField] private int _resolution = 96;
        [SerializeField] private Vector2 _domainSizeXz = new Vector2(14.0f, 14.0f);
        [SerializeField] private float _slopeScale = 2.80f;
        [SerializeField] private DynamicWaveParams _waveParams = DynamicWaveParams.Default;

        private readonly WoterDynamicWaveGpuBuffers _buffers = new WoterDynamicWaveGpuBuffers();
        private readonly Vector4[] _segBuffer = new Vector4[MaxWakeSegments];
        private readonly Vector4[] _paramBuffer = new Vector4[MaxWakeSegments];

        private int _queuedWakeCount;
        private float _stepAccumulator;
        private float _idleSeconds = 999.0f;
        private float _currentFade;
        private bool _isSleeping = true;

        public bool IsSleeping => _isSleeping;
        public float CurrentFade => _currentFade;
        public float WaterSurfaceY => transform.position.y;
        public int TotalBlitDispatches => _buffers.TotalBlitDispatches;
        public RenderTexture DynamicLutTexture => _buffers.DynamicLutTexture;
        public Vector4 PackedBounds => DynamicWaveSimulationCore.PackPoolBounds(
            new Vector2(transform.position.x, transform.position.z), _domainSizeXz);

        public DynamicWaveParams WaveParams
        {
            get => _waveParams;
            set => _waveParams = value.Clamped();
        }

        public Vector2 DomainSizeXz
        {
            get => _domainSizeXz;
            set => _domainSizeXz = new Vector2(Mathf.Max(value.x, 1.0f), Mathf.Max(value.y, 1.0f));
        }

        public int Resolution
        {
            get => _resolution;
            set => _resolution = Mathf.Clamp(value, 32, 256);
        }

        private void OnEnable()
        {
            ActiveField = this;
            Shader.SetGlobalVector(GlobalBoundsId, PackedBounds);
            Shader.SetGlobalFloat(GlobalFadeId, 0.0f);
        }

        private void OnDisable()
        {
            if (ActiveField == this) ActiveField = null;
            Shader.SetGlobalFloat(GlobalFadeId, 0.0f);
            _buffers.Release();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            StepSimulation(Time.deltaTime);
        }

        /// <summary>
        /// Enqueues a swept-capsule wake segment; coalesces contiguous high-FPS sub-frame moves into one
        /// continuous capsule until the next 30 Hz simulation tick fires (zero rings, minimal GPU blits).
        /// </summary>
        public void QueueWakeSegment(SweptWakeSegment segment)
        {
            if (!DynamicWaveSimulationCore.IsSegmentInsidePool(segment)) return;

            Vector4 nextSeg = segment.ToSegmentVector();
            Vector4 nextPrm = segment.ToParamVector();

            for (int i = 0; i < _queuedWakeCount; i++)
            {
                Vector2 prevEnd = new Vector2(_segBuffer[i].z, _segBuffer[i].w);
                if ((prevEnd - segment.PrevUv).sqrMagnitude < 1e-4f)
                {
                    _segBuffer[i].z = nextSeg.z;
                    _segBuffer[i].w = nextSeg.w;
                    _paramBuffer[i].y = Mathf.Max(_paramBuffer[i].y, nextPrm.y);
                    _idleSeconds = 0.0f;
                    _isSleeping = false;
                    return;
                }
            }

            if (_queuedWakeCount >= MaxWakeSegments) return;
            _segBuffer[_queuedWakeCount] = nextSeg;
            _paramBuffer[_queuedWakeCount] = nextPrm;
            _queuedWakeCount++;
            _idleSeconds = 0.0f;
            _isSleeping = false;
        }

        /// <summary>
        /// Advances the wave simulation at a strict 30 Hz cadence (max 1 GPU step/frame).
        /// Skips all GPU blits at 0.00 ms cost whenever the water field is asleep.
        /// </summary>
        public void StepSimulation(float deltaTime)
        {
            float dt = Mathf.Clamp(deltaTime, 0.0f, 0.05f);
            if (_isSleeping && _queuedWakeCount == 0)
            {
                _currentFade = 0.0f;
                Shader.SetGlobalFloat(GlobalFadeId, 0.0f);
                return;
            }

            if (!_buffers.EnsureAllocated(_resolution)) return;

            DynamicWaveParams cfg = _waveParams.Clamped();
            if (_queuedWakeCount == 0) _idleSeconds += dt;

            float fade = DynamicWaveSimulationCore.ComputeArtificialFadeFactor(_idleSeconds, cfg);
            if (fade <= 1e-4f && _queuedWakeCount == 0)
            {
                ClearSimulation();
                return;
            }

            _stepAccumulator += dt;
            if (_stepAccumulator >= FixedStepSeconds)
            {
                _stepAccumulator = Mathf.Min(_stepAccumulator - FixedStepSeconds, FixedStepSeconds);
                DispatchQueuedStep(cfg);
            }

            _currentFade = fade;
            Shader.SetGlobalTexture(GlobalLutId, _buffers.DynamicLutTexture);
            Shader.SetGlobalVector(GlobalBoundsId, PackedBounds);
            Shader.SetGlobalFloat(GlobalFadeId, _currentFade);
        }

        public void ClearSimulation()
        {
            _queuedWakeCount = 0;
            _stepAccumulator = 0.0f;
            _isSleeping = true;
            _currentFade = 0.0f;
            _idleSeconds = _waveParams.Clamped().AutoSleepSeconds;
            _buffers.ClearAll();
            Shader.SetGlobalFloat(GlobalFadeId, 0.0f);
        }

        private void DispatchQueuedStep(DynamicWaveParams cfg)
        {
            _buffers.DispatchStep(new DynamicWaveStepInput
            {
                Params = cfg,
                SlopeScale = _slopeScale,
                WakeCount = _queuedWakeCount,
                Segments = _segBuffer,
                SegmentParams = _paramBuffer
            });
            _queuedWakeCount = 0;
        }
    }
}
