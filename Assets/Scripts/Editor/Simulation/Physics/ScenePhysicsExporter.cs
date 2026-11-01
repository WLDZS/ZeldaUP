using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Simulation.Physics
{
    /// <summary>只在编辑器边界把场景碰撞盒量化为共享配置，不从客户端场景创建网络 Actor。</summary>
    public static class ScenePhysicsExporter
    {
        private const string DirectoryPath = "Assets/Resources/Configs/Worlds";

        [MenuItem("Tools/Zelda/物理/导出当前场景碰撞")]
        public static void ExportCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            int count = Export(scene);
            Debug.Log($"已导出 {scene.name} 的 {count} 个定点碰撞盒，并同步到 LockstepServer/Configs/Worlds。");
        }

        public static void ExportLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                // 只自动更新已有的场景配置；独立物理测试场景不会被隐式导出。
                if (scene.isLoaded && File.Exists(ConfigPath(scene))) Export(scene);
            }
        }

        public static int Export(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("请先保存需要导出碰撞的场景。");
            var boxes = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PhysicsActorPreview>(true))
                .Where(preview => preview.enabled && preview.gameObject.activeInHierarchy)
                .OrderBy(preview => HierarchyKey(preview.transform), StringComparer.Ordinal)
                .Select(preview =>
                {
                    preview.ValidateConfig();
                    ComponentConfig component = preview.Config.Components.FirstOrDefault(c => c.Type == nameof(BoxColliderComponent));
                    if (component == null) return null;
                    BoxColliderConfig box = (component.BoxCollider ?? new BoxColliderConfig()).Clone();
                    var shape = box.CreateShape(preview.ReadAuthoringPosition());
                    box.CenterXRaw = shape.Center.X.RawValue;
                    box.CenterYRaw = shape.Center.Y.RawValue;
                    box.CenterZRaw = shape.Center.Z.RawValue;
                    return box;
                }).Where(box => box != null).ToArray();
            var config = new ScenePhysicsConfig { Boxes = boxes };
            config.Validate();
            if (!AssetDatabase.IsValidFolder(DirectoryPath))
                AssetDatabase.CreateFolder("Assets/Resources/Configs", "Worlds");
            string path = ConfigPath(scene);
            string json = JsonUtility.ToJson(config, true) + "\n";
            if (!File.Exists(path) || File.ReadAllText(path) != json)
            {
                File.WriteAllText(path, json);
                AssetDatabase.ImportAsset(path);
            }
            string serverRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../LockstepServer"));
            if (System.IO.Directory.Exists(serverRoot))
            {
                string serverPath = Path.Combine(serverRoot, "Configs/Worlds", scene.name + ".json");
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(serverPath));
                if (!File.Exists(serverPath) || File.ReadAllText(serverPath) != json) File.WriteAllText(serverPath, json);
            }
            return boxes.Length;
        }

        private static string ConfigPath(Scene scene) => DirectoryPath + "/" + scene.name + ".json";
        private static string HierarchyKey(Transform value) =>
            (value.parent == null ? "" : HierarchyKey(value.parent) + "/") + value.GetSiblingIndex().ToString("D5") + ":" + value.name;
    }
}
