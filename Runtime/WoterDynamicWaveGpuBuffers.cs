using UnityEngine;

namespace Is.Pig.WoterShoder
{
    public struct DynamicWaveStepInput
    {
        public DynamicWaveParams Params;
        public float SlopeScale;
        public int WakeCount;
        public Vector4[] Segments;
        public Vector4[] SegmentParams;
    }

    /// <summary>
    /// Owns the single-pass ping-pong ARGBHalf wave-state & unified LUT RenderTextures
    /// (R=dh/dx, G=dh/dz, B=hCurr, A=hPrev): 1 Graphics.Blit per step, 2 RTs total.
    /// </summary>
    public sealed class WoterDynamicWaveGpuBuffers
    {
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int PropagationId = Shader.PropertyToID("_WavePropagation");
        private static readonly int DampingId = Shader.PropertyToID("_WaveDamping");
        private static readonly int EdgeBounceId = Shader.PropertyToID("_EdgeBounce");
        private static readonly int SlopeScaleId = Shader.PropertyToID("_SlopeScale");
        private static readonly int WakeCountId = Shader.PropertyToID("_WoterWakeCount");
        private static readonly int WakeSegsId = Shader.PropertyToID("_WoterWakeSegs");
        private static readonly int WakeParamsId = Shader.PropertyToID("_WoterWakeParams");

        private RenderTexture _stateA;
        private RenderTexture _stateB;
        private Material _simMaterial;

        public RenderTexture DynamicLutTexture => _stateA;
        public int TotalBlitDispatches { get; private set; }

        public bool EnsureAllocated(int resolution)
        {
            int res = Mathf.Clamp(resolution, 32, 256);
            if (_stateA != null && _stateA.width == res && _simMaterial != null) return true;

            Release();
            Shader simShader = Shader.Find("Hidden/WoterShoder/DynamicWaveSimulation");
            if (simShader == null) return false;

            _simMaterial = new Material(simShader) { hideFlags = HideFlags.HideAndDontSave };
            _stateA = CreateSimRt(res);
            _stateB = CreateSimRt(res);
            ClearAll();
            return true;
        }

        public void DispatchStep(DynamicWaveStepInput input)
        {
            if (_simMaterial == null || _stateA == null) return;

            DynamicWaveParams p = input.Params.Clamped();
            float effDamping = FluidOpticsAndViscosityMath.ComputeViscousWakeDamping(p.Damping, p.Viscosity);
            _simMaterial.SetFloat(PropagationId, p.PropagationSpeedSq);
            _simMaterial.SetFloat(DampingId, effDamping);
            _simMaterial.SetFloat(EdgeBounceId, p.EdgeBounce);
            _simMaterial.SetFloat(SlopeScaleId, input.SlopeScale);
            _simMaterial.SetInt(WakeCountId, input.WakeCount);
            _simMaterial.SetVectorArray(WakeSegsId, input.Segments);
            _simMaterial.SetVectorArray(WakeParamsId, input.SegmentParams);
            _simMaterial.SetTexture(MainTexId, _stateA);

            Graphics.Blit(_stateA, _stateB, _simMaterial, 0);
            RenderTexture swap = _stateA;
            _stateA = _stateB;
            _stateB = swap;
            TotalBlitDispatches++;
        }

        public void ClearAll()
        {
            ClearRt(_stateA);
            ClearRt(_stateB);
        }

        public void Release()
        {
            ReleaseRt(ref _stateA);
            ReleaseRt(ref _stateB);
            if (_simMaterial != null)
            {
                if (Application.isPlaying) Object.Destroy(_simMaterial);
                else Object.DestroyImmediate(_simMaterial);
                _simMaterial = null;
            }
        }

        private static RenderTexture CreateSimRt(int size)
        {
            RenderTexture rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            rt.Create();
            return rt;
        }

        private static void ClearRt(RenderTexture rt)
        {
            if (rt == null) return;
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = prev;
        }

        private static void ReleaseRt(ref RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            if (Application.isPlaying) Object.Destroy(rt);
            else Object.DestroyImmediate(rt);
            rt = null;
        }
    }
}
