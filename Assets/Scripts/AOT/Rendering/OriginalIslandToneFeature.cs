using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Zelda.OriginalPreview
{
    // Reuse URP's own RenderGraph fullscreen pass and color-buffer copy.
    // The scene's binding component opts in independently of its file name.
    public sealed class OriginalIslandToneFeature : FullScreenPassRendererFeature
    {
        // Source character consumers sample neighboring opaque depths during
        // their ForwardOnly draw. An input request before opaques lets URP
        // schedule its own depth prepass/copy for this opt-in camera.
        readonly CharacterDepthInput characterDepth = new();

        sealed class CharacterDepthInput : ScriptableRenderPass
        {
            public CharacterDepthInput()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            // This pass only declares the material's pipeline input. URP's
            // renderer owns creation/publication of _CameraDepthTexture.
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData) { }
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var bindings = OriginalIslandFogBindings.ForCamera(renderingData.cameraData.camera);
            if (!bindings) return;
            if (bindings.CharacterLightingCube) renderer.EnqueuePass(characterDepth);
            var material = passMaterial;
            if (bindings.ToneParameters) passMaterial = bindings.ToneParameters;
            try { base.AddRenderPasses(renderer, ref renderingData); }
            finally { passMaterial = material; }
        }
    }
}
