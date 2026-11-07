using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Zelda.Editor.Skills;
using Zelda.Simulation.Configs;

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
            ValidateConfigs();
            PrefabCatalogBuilder.Build();
        }

        /// <summary>只读检查配置目录、技能定义及 Actor 引用，不导出场景或生成资产。</summary>
        public static void ValidateConfigs()
        {
            // Resources 只提供资源名；固定分组和扁平目录，才能无损还原指纹使用的相对路径。
            foreach (string file in Directory.GetFiles(ConfigDirectory, "*", SearchOption.AllDirectories))
            {
                if (Path.GetExtension(file) == ".meta") continue;
                string relativePath = Path.GetRelativePath(ConfigDirectory, file).Replace('\\', '/');
                if (relativePath == PhysicsLayerConfig.FileName) continue;
                string group = Path.GetDirectoryName(relativePath);
                if ((group != "Actors" && group != "Worlds" && group != "Skills" && group != "SkillGraphs" && group != "HitDetectors" && group != "HitTracks")
                    || Path.GetExtension(file) != ".json")
                    throw new InvalidDataException($"配置只支持交互层配置及 Actors、Worlds、Skills、SkillGraphs、HitDetectors、HitTracks 的平铺 JSON，不允许子目录或其他文件：{relativePath}");
            }
            JsonUtility.FromJson<PhysicsLayerConfig>(File.ReadAllText(Path.Combine(ConfigDirectory, PhysicsLayerConfig.FileName))).Validate();
            var library = SkillConfigFiles.BuildLibrary(SkillConfigFiles.LoadSkills(), SkillConfigFiles.LoadGraphs(), includeTracks: true);
            string actorDirectory = Path.Combine(ConfigDirectory, "Actors");
            var actors = Directory.Exists(actorDirectory)
                ? Directory.GetFiles(actorDirectory, "*.json", SearchOption.TopDirectoryOnly)
                    .Select(file => JsonUtility.FromJson<ActorConfig>(File.ReadAllText(file)))
                : Enumerable.Empty<ActorConfig>();
            SkillConfigFiles.ValidateActorGraphs(actors, library);
            SkillHitTrackBaker.ValidateProfiles();
        }
    }
}
