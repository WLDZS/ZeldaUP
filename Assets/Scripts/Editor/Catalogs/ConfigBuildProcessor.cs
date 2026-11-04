using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Zelda.Editor.Catalogs
{
    /// <summary>进入 Play 和构建前导出场景配置、检查目录，并更新预制体清单。</summary>
    [InitializeOnLoad]
    public sealed class ConfigBuildProcessor : BuildPlayerProcessor
    {
        public const string AssetDirectory = "Packages/com.zelda.shared/Resources/Configs";
        public static string ConfigDirectory => FileUtil.GetPhysicalPath(AssetDirectory);

        static ConfigBuildProcessor()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            try { PrepareConfigs(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.isPlaying = false;
            }
        }

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            PrepareConfigs();
        }

        public static void PrepareConfigs()
        {
            Physics.ScenePhysicsExporter.ExportLoadedScenes();
            // Resources 只提供资源名；固定两组平铺 JSON，才能无损还原指纹使用的相对路径。
            foreach (string file in Directory.GetFiles(ConfigDirectory, "*", SearchOption.AllDirectories))
            {
                if (Path.GetExtension(file) == ".meta") continue;
                string relativePath = Path.GetRelativePath(ConfigDirectory, file).Replace('\\', '/');
                string group = Path.GetDirectoryName(relativePath);
                if ((group != "Actors" && group != "Worlds") || Path.GetExtension(file) != ".json")
                    throw new InvalidDataException($"配置只支持 Actors/*.json 和 Worlds/*.json，不允许子目录或其他文件：{relativePath}");
            }
            PrefabCatalogBuilder.Build();
        }
    }
}
