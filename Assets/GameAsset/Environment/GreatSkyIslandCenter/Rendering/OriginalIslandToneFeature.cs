using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Zelda.OriginalPreview
{
    // Reuse URP's own RenderGraph fullscreen pass and color-buffer copy.
    // The existing renderer can serve other scenes without applying this effect.
    public sealed class OriginalIslandToneFeature : FullScreenPassRendererFeature
    {
        const string ScenePath = "Assets/GameAsset/Scenes/GreatSkyIslandCenter.unity";

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (IsIslandCamera(renderingData.cameraData.camera)) base.AddRenderPasses(renderer, ref renderingData);
        }

        internal static bool IsIslandCamera(Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView)
                return false;
            bool island = camera.gameObject.scene.path == ScenePath;
            if (camera.cameraType == CameraType.SceneView)
                island = SceneManager.GetActiveScene().path == ScenePath;
            return island;
        }
    }
}
