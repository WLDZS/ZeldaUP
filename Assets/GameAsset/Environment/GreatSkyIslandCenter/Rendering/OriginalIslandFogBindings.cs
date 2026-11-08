using UnityEngine;
using UnityEngine.Rendering;

namespace Zelda.OriginalPreview
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class OriginalIslandFogBindings : MonoBehaviour
    {
        public Material Parameters;
        static readonly string[] Vectors =
        {
            "_BetaRayleigh", "_Phase", "_SunDirection", "_SunColor", "_ScatterDistance", "_ScatterCoeff"
        };

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 0);
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 0);
            if (!Parameters || gameObject.scene.path != "Assets/GameAsset/Scenes/GreatSkyIslandCenter.unity"
                || !OriginalIslandToneFeature.IsIslandCamera(camera)) return;
            Shader.SetGlobalTexture("_OriginalIslandFogInscatter", Parameters.GetTexture("_Inscatter"));
            foreach (string property in Vectors)
                Shader.SetGlobalVector("_OriginalIslandFog" + property.Substring(1), Parameters.GetVector(property));
            Shader.SetGlobalFloat("_OriginalIslandFogObserverAltitude", Parameters.GetFloat("_ObserverAltitude"));
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 1);
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 0);
        }
    }
}
