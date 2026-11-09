using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.Scripting.LifecycleManagement;

namespace Zelda.OriginalPreview
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class OriginalIslandFogBindings : MonoBehaviour
    {
        public Material Parameters;
        public Material ToneParameters;
        public Cubemap CharacterLightingCube;
        // Native Env[5] RGB, already light diffuse color * intensity. Kept
        // separate from Unity Light units; the latter still supplies shadows.
        public Vector3 MainLightColor = Vector3.one;
        // Original constructor initial state. Native GPU shadow-statistics
        // feedback updates SSBO20/21 later; that feedback is not ported here.
        public float CharacterSkyVisibility = 1f;
        public float CharacterShadowBias = 1f;
        public float CharacterBaseLightRatio = 1f;
        public Vector3 CharacterSceneAdjust = Vector3.one;
        // OnEnable/OnDisable 管理登记与渲染回调订阅。
        [NoAutoStaticsCleanup]
        static readonly List<OriginalIslandFogBindings> ActiveBindings = new();
        static readonly string[] Vectors =
        {
            "_BetaRayleigh", "_Phase", "_SunDirection", "_SunColor", "_ScatterDistance", "_ScatterCoeff"
        };

        void OnEnable()
        {
            if (ActiveBindings.Count == 0)
            {
                RenderPipelineManager.beginCameraRendering += BeginCamera;
                RenderPipelineManager.endCameraRendering += EndCamera;
            }
            ActiveBindings.Add(this);
        }

        void OnDisable()
        {
            ActiveBindings.Remove(this);
            if (ActiveBindings.Count == 0)
            {
                RenderPipelineManager.beginCameraRendering -= BeginCamera;
                RenderPipelineManager.endCameraRendering -= EndCamera;
            }
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 0);
            Shader.SetGlobalFloat("_OriginalCharacterLightingEnabled", 0);
        }

        internal static OriginalIslandFogBindings ForCamera(Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView)
                return null;
            var scene = camera.cameraType == CameraType.SceneView
                ? SceneManager.GetActiveScene() : camera.gameObject.scene;
            foreach (var bindings in ActiveBindings)
                if (bindings && bindings.gameObject.scene == scene &&
                    bindings.ToneParameters) return bindings;
            return null;
        }

        static void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 0);
            Shader.SetGlobalFloat("_OriginalCharacterLightingEnabled", 0);
            var bindings = ForCamera(camera);
            if (!bindings) return;
            if (bindings.CharacterLightingCube)
            {
                var lighting = OriginalActorLighting.EvaluateCubemap(bindings.CharacterLightingCube,
                    camera.cameraToWorldMatrix, bindings.CharacterSkyVisibility);
                Shader.SetGlobalVector("_OriginalCharacterAmbientTop", lighting.Top);
                Shader.SetGlobalVector("_OriginalCharacterAmbientBottom", lighting.Bottom);
                Shader.SetGlobalVector("_OriginalCharacterSceneAdjust", bindings.CharacterSceneAdjust);
                Shader.SetGlobalVector("_OriginalMainLightColor", bindings.MainLightColor);
                Shader.SetGlobalFloat("_OriginalCharacterShadowBias", bindings.CharacterShadowBias);
                Shader.SetGlobalFloat("_OriginalCharacterBaseLightRatio", bindings.CharacterBaseLightRatio);
                // Native Context field7: (aspect*tan(fovy/2),tan(fovy/2),
                // fovyRadians,0). Use this camera's actual perspective scale.
                float tanHalfFovy = 1f / camera.projectionMatrix.m11;
                Shader.SetGlobalVector("_OriginalCharacterFovyParam", new Vector4(
                    1f / camera.projectionMatrix.m00, tanHalfFovy,
                    2f * Mathf.Atan(tanHalfFovy), 0f));
                Shader.SetGlobalFloat("_OriginalCharacterLightingEnabled", 1);
            }
            if (!bindings.Parameters) return;
            var parameters = bindings.Parameters;
            Shader.SetGlobalTexture("_OriginalIslandFogInscatter", parameters.GetTexture("_Inscatter"));
            foreach (string property in Vectors)
                Shader.SetGlobalVector("_OriginalIslandFog" + property.Substring(1), parameters.GetVector(property));
            Shader.SetGlobalFloat("_OriginalIslandFogObserverAltitude", parameters.GetFloat("_ObserverAltitude"));
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 1);
        }

        static void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            Shader.SetGlobalFloat("_OriginalIslandFogEnabled", 0);
            Shader.SetGlobalFloat("_OriginalCharacterLightingEnabled", 0);
        }
    }
}
