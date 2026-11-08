using UnityEngine.Rendering.Universal;

namespace Zelda.OriginalPreview
{
    public sealed class OriginalIslandFogFeature : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (OriginalIslandToneFeature.IsIslandCamera(renderingData.cameraData.camera))
                base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}
