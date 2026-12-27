using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace InkBlade.Core
{
    public sealed class InkWashPostProcessFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material material;
        [SerializeField] private RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;

        private InkWashRenderPass _pass;

        public Material Material
        {
            get => material;
            set => material = value;
        }

        public RenderPassEvent PassEvent
        {
            get => passEvent;
            set => passEvent = value;
        }

        public static bool ShouldRenderCamera(CameraType cameraType, bool isPreviewCamera)
        {
            return !isPreviewCamera && (cameraType == CameraType.Game || cameraType == CameraType.SceneView);
        }

        public override void Create()
        {
            _pass = new InkWashRenderPass(name);
            _pass.renderPassEvent = passEvent;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null)
            {
                return;
            }

            ref var cameraData = ref renderingData.cameraData;
            if (!ShouldRenderCamera(cameraData.cameraType, cameraData.isPreviewCamera))
            {
                return;
            }

            if (_pass == null)
            {
                _pass = new InkWashRenderPass(name);
            }

            _pass.renderPassEvent = passEvent;
            _pass.Setup(material);
            // Declare inputs here so URP 14 schedules DepthNormalPrepass before enqueueing.
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Color);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.Dispose();
            _pass = null;
        }

        private sealed class InkWashRenderPass : ScriptableRenderPass
        {
            private const string TempColorName = "_InkWashTempColor";

            private Material _material;
            private RTHandle _tempColorTarget;

            public InkWashRenderPass(string passName)
            {
                profilingSampler = new ProfilingSampler(passName);
            }

            public void Setup(Material mat)
            {
                _material = mat;
            }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Color);
                var desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = (int)DepthBits.None;
                desc.msaaSamples = 1;
                RenderingUtils.ReAllocateIfNeeded(
                    ref _tempColorTarget,
                    desc,
                    FilterMode.Bilinear,
                    TextureWrapMode.Clamp,
                    name: TempColorName);
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_material == null || _tempColorTarget == null)
                {
                    return;
                }

                ref var cameraData = ref renderingData.cameraData;
                if (!ShouldRenderCamera(cameraData.cameraType, cameraData.isPreviewCamera))
                {
                    return;
                }

                var colorTarget = cameraData.renderer.cameraColorTargetHandle;
                if (colorTarget == null || colorTarget.rt == null)
                {
                    return;
                }

                var cmd = CommandBufferPool.Get(profilingSampler.name);
                using (new ProfilingScope(cmd, profilingSampler))
                {
                    Blitter.BlitCameraTexture(cmd, colorTarget, _tempColorTarget, _material, 0);
                    Blitter.BlitCameraTexture(cmd, _tempColorTarget, colorTarget);
                }

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public void Dispose()
            {
                _tempColorTarget?.Release();
                _tempColorTarget = null;
            }
        }
    }
}
