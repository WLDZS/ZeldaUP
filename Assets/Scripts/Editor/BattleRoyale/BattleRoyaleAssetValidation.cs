using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>独立编辑态渲染，检查正式模型/地图引用；不是运行游戏或联网验收。</summary>
    public static class BattleRoyaleAssetValidation
    {
        public static void Capture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("仅编辑态捕获。");
            Scene active = SceneManager.GetActiveScene();
            UnityEngine.Object[] selection = Selection.objects;
            Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(stage);
            Scene preview = default;
            try
            {
                preview = EditorSceneManager.OpenPreviewScene(BattleRoyaleMapBuilder.ScenePath);
                foreach (Camera camera in preview.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true))) camera.enabled = false;
                foreach (Canvas canvas in preview.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true))) canvas.enabled = false;
                var cameraObject = new GameObject("Asset validation camera");
                SceneManager.MoveGameObjectToScene(cameraObject, preview);
                var capture = cameraObject.AddComponent<Camera>();
                capture.enabled = false;
                capture.clearFlags = CameraClearFlags.SolidColor;
                capture.backgroundColor = new Color(.11f, .15f, .17f);
                capture.nearClipPlane = .05f; capture.farClipPlane = 150;
                capture.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(preview);
                var data = capture.GetUniversalAdditionalCameraData();
                data.requiresColorTexture = data.requiresDepthTexture = true;
                string worldPath = Path.Combine(ConfigBuildProcessor.ConfigDirectory, BattleRoyaleMapBuilder.WorldKey);
                var world = JsonUtility.FromJson<ScenePhysicsConfig>(File.ReadAllText(worldPath));
                var items = new GameObject("Validation item instances");
                SceneManager.MoveGameObjectToScene(items, preview);
                foreach (SceneItemData item in world.Items)
                {
                    var config = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(Path.Combine(ConfigBuildProcessor.ConfigDirectory, item.ActorConfigKey)));
                    string guid = config.Components.Single(c => c.Type == nameof(PrefabComp)).Prefab.PrefabKey;
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)), preview);
                    instance.transform.SetParent(items.transform, false);
                    instance.transform.SetPositionAndRotation(new Vector3(F(item.PositionXRaw), F(item.PositionYRaw), F(item.PositionZRaw)),
                        new Quaternion(F(item.RotationXRaw), F(item.RotationYRaw), F(item.RotationZRaw), F(item.RotationWRaw)));
                }
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../work/validation/battle_royale_v1"));
                Directory.CreateDirectory(directory);
                capture.orthographic = true; capture.orthographicSize = 29;
                capture.transform.SetPositionAndRotation(new Vector3(0, 65, 0), Quaternion.Euler(90, 0, 0));
                Render(capture, Path.Combine(directory, "BattleRoyale01-layout.png"), 1400, 1400);
                items.SetActive(false);
                var samples = new GameObject("Validation item samples");
                SceneManager.MoveGameObjectToScene(samples, preview);
                string[] keys = { "RoastedMeat", "StaminaFood", "SmokeFruit", "BombFlower" };
                for (int i = 0; i < keys.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BattleRoyaleItemImporter.Target + "/Prefabs/" + keys[i] + "Visual.prefab");
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                    instance.transform.SetParent(samples.transform, false);
                    instance.transform.position = new Vector3((i - 1.5f) * 1.2f, .02f, 0);
                }
                capture.orthographic = false; capture.fieldOfView = 38;
                capture.transform.position = new Vector3(0, 2.2f, -6.5f);
                capture.transform.LookAt(new Vector3(0, .25f, 0));
                Render(capture, Path.Combine(directory, "BattleRoyaleItems.png"), 1600, 650);
                samples.SetActive(false);
                string[] effects = { BattleRoyaleCueImporter.SmokePrefabPath, BattleRoyaleCueImporter.ExplosionPrefabPath,
                    BattleRoyaleCueImporter.WarningPrefabPath };
                for (int i = 0; i < effects.Length; i++)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(effects[i]), preview);
                    instance.transform.localScale = i == 0 ? new Vector3(3, 1, 3) : i == 1 ? Vector3.one * 3 : Vector3.one;
                    if (i == 2) instance.transform.position = Vector3.up * .6f;
                    foreach (ParticleSystem particles in instance.GetComponentsInChildren<ParticleSystem>())
                    {
                        particles.useAutoRandomSeed = false; particles.randomSeed = 42;
                        particles.Simulate(i == 0 ? .9f : i == 1 ? .2f : .4f, false, true, false);
                    }
                    if (instance.GetComponentsInChildren<ParticleSystem>().Sum(p => p.particleCount) == 0)
                        throw new InvalidDataException("编辑态效果没有产生粒子：" + effects[i]);
                    capture.fieldOfView = i == 2 ? 28 : 50;
                    capture.transform.position = new Vector3(5, 4, -7);
                    capture.transform.LookAt(new Vector3(0, i == 2 ? .4f : 1.2f, 0));
                    Render(capture, Path.Combine(directory, "BattleRoyaleEffect-" + Path.GetFileNameWithoutExtension(effects[i]) + ".png"), 1200, 800);
                    UnityEngine.Object.DestroyImmediate(instance);
                }
                Debug.Log("已保存正式资产的独立编辑态GPU预览；未进入Play。");
            }
            finally
            {
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(stage, true);
                Selection.objects = selection;
            }
        }

        private static float F(long raw) => (float)((double)raw / 4294967296L);
        private static void Render(Camera camera, string path, int width, int height)
        {
            camera.aspect = (float)width / height;
            var hdr = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var display = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            Texture2D read = null;
            try
            {
                hdr.Create(); display.Create();
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = hdr };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderPipeline.SubmitRenderRequest(camera, request);
                GL.sRGBWrite = true; Graphics.Blit(hdr, display); RenderTexture.active = display;
                read = new Texture2D(width, height, TextureFormat.RGB24, false);
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0); read.Apply();
                File.WriteAllBytes(path, read.EncodeToPNG());
            }
            finally
            {
                GL.sRGBWrite = srgb; RenderTexture.active = previous;
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
                hdr.Release(); display.Release();
                UnityEngine.Object.DestroyImmediate(hdr); UnityEngine.Object.DestroyImmediate(display);
            }
        }
    }
}
