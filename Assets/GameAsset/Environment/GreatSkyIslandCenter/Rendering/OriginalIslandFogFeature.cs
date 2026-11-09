using UnityEngine.Rendering.Universal;

namespace Zelda.OriginalPreview
{
    public sealed class OriginalIslandFogFeature : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var bindings = OriginalIslandFogBindings.ForCamera(renderingData.cameraData.camera);
            if (!bindings || !bindings.Parameters) return;
            var material = passMaterial;
            passMaterial = bindings.Parameters;
            try { base.AddRenderPasses(renderer, ref renderingData); }
            finally { passMaterial = material; }
        }
    }
}
