using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Physics
{
    /// <summary>只在编辑器边界把场景碰撞盒量化为共享配置，不从客户端场景创建网络 Actor。</summary>
    public static class ScenePhysicsExporter
    {
        private static string DirectoryPath => ConfigBuildProcessor.ConfigDirectory + "/Worlds";

        [MenuItem("Tools/Zelda/物理/导出当前场景碰撞")]
        public static void ExportCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            int count = Export(scene);
            Debug.Log($"已导出 {scene.name} 的 {count} 个定点碰撞盒：{ConfigPath(scene)}");
        }

        public static void ExportLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                // 只自动更新已有配置的场景；新场景需首次手动导出。
                if (scene.isLoaded && File.Exists(ConfigPath(scene))) Export(scene);
            }
        }

        public static int Export(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("请先保存需要导出碰撞的场景。");
            var boxes = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PhysicsPreview>(true))
                .Where(preview => preview.enabled && preview.gameObject.activeInHierarchy)
                .OrderBy(preview => HierarchyKey(preview.transform), StringComparer.Ordinal)
                .Select(preview =>
                {
                    preview.ValidateConfig();
                    CompConfig component = preview.Config.Components.FirstOrDefault(c => c.Type == nameof(BoxColliderComp));
                    if (component == null) return null;
                    BoxColliderConfig box = (component.BoxCollider ?? new BoxColliderConfig()).Clone();
                    var shape = box.CreateShape(preview.ReadAuthoringPosition());
                    box.CenterXRaw = shape.Center.X.RawValue;
                    box.CenterYRaw = shape.Center.Y.RawValue;
                    box.CenterZRaw = shape.Center.Z.RawValue;
                    return box;
                }).Where(box => box != null).ToArray();
            string path = ConfigPath(scene);
            // 场景物品由独立作者流程生成；碰撞导出只替换静态盒，不能清空 Items。
            var config = File.Exists(path)
                ? JsonUtility.FromJson<ScenePhysicsConfig>(File.ReadAllText(path))
                : new ScenePhysicsConfig();
            config.Boxes = boxes;
            config.Validate();
            System.IO.Directory.CreateDirectory(DirectoryPath);
            string json = JsonUtility.ToJson(config, true) + "\n";
            if (!File.Exists(path) || File.ReadAllText(path) != json)
            {
                File.WriteAllText(path, json);
                AssetDatabase.ImportAsset(FileUtil.GetLogicalPath(path));
            }
            return boxes.Length;
        }

        private static string ConfigPath(Scene scene) => DirectoryPath + "/" + scene.name + ".json";
        private static string HierarchyKey(Transform value) =>
            (value.parent == null ? "" : HierarchyKey(value.parent) + "/") + value.GetSiblingIndex().ToString("D5") + ":" + value.name;
    }
}
