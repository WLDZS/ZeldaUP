using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Skills;

namespace Zelda.Editor.Skills
{
    /// <summary>编辑器读取和校验共享技能 JSON；键与无扩展名的文件名一致。</summary>
    public static class SkillConfigFiles
    {
        public static string SkillsDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Skills");
        public static string GraphsDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "SkillGraphs");
        public static string DetectorsDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "HitDetectors");
        public static string TracksDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "HitTracks");

        public static Dictionary<string, SkillConfigData> LoadSkills() => Load<SkillConfigData>(SkillsDirectory);
        public static Dictionary<string, SkillGraphConfigData> LoadGraphs() => Load<SkillGraphConfigData>(GraphsDirectory);
        public static Dictionary<string, HitDetectorData> LoadDetectors() => Load<HitDetectorData>(DetectorsDirectory);
        public static Dictionary<string, HitTrackSetData> LoadTracks() => Load<HitTrackSetData>(TracksDirectory);
        public static Dictionary<string, ActorConfig> LoadActors() => Load<ActorConfig>(Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Actors"));

        public static WeaponDefinition[] LoadWeapons() => LoadActors()
            .Values.SelectMany(actor => actor.Components).Where(component => component.Type == nameof(WeaponPickupComp))
            .Select(component => component.WeaponPickup).ToArray();

        public static SkillLibrary BuildLibrary(IDictionary<string, SkillConfigData> skills,
            IDictionary<string, SkillGraphConfigData> graphs, IDictionary<string, HitDetectorData> detectors = null,
            bool includeTracks = false)
        {
            detectors ??= LoadDetectors();
            foreach (string key in skills.Keys) ValidateKey(key);
            foreach (string key in graphs.Keys) ValidateKey(key);
            foreach (string key in detectors.Keys) ValidateKey(key);
            return new SkillLibrary(
                skills.OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => item.Value.ToConfig(item.Key)),
                graphs.OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => item.Value.ToConfig(item.Key)),
                detectors.OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => item.Value.ToConfig(item.Key)),
                includeTracks ? LoadTracks().Values : null);
        }

        public static void ValidateActorSkills(IEnumerable<ActorConfig> actors, SkillLibrary library)
        {
            foreach (ActorConfig actor in actors)
            {
                if (actor?.Components == null) throw new InvalidDataException("Actor 配置缺少组件列表。");
                foreach (CompConfig component in actor.Components)
                {
                    if (component == null) throw new InvalidDataException("Actor 配置包含空组件。");
                    if (component.Type == nameof(WeaponPickupComp))
                    {
                        component.WeaponPickup.Validate();
                        try { library.GetGraph(component.WeaponPickup.SkillGraphKey); }
                        catch (KeyNotFoundException error)
                        {
                            throw new InvalidDataException($"武器引用的连携图不存在：{component.WeaponPickup.SkillGraphKey}", error);
                        }
                    }
                    else if (component.Type == nameof(CombatStateComp))
                    {
                        var combat = component.CombatState ?? new CombatStateConfig();
                        foreach (string key in new[] { combat.HitSkillKey, combat.LaunchSkillKey, combat.GetUpSkillKey }.Where(key => !string.IsNullOrEmpty(key)))
                            try { library.Get(key); }
                            catch (KeyNotFoundException error) { throw new InvalidDataException($"角色引用的受击技能不存在：{key}", error); }
                    }
                }
            }
        }

        /// <summary>约束键为可跨平台保存的单一文件名，不允许路径和非法字符。</summary>
        public static void ValidateKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || key != key.Trim() || key == "." || key == ".."
                || key.EndsWith(".", StringComparison.Ordinal) || key.IndexOfAny("<>:\"/\\|?*".ToCharArray()) >= 0
                || key.Any(char.IsControl))
                throw new ArgumentException("配置键必须是单一文件名，不能包含路径或非法字符。", nameof(key));
        }

        private static Dictionary<string, T> Load<T>(string directory) where T : class
        {
            var configs = new Dictionary<string, T>(StringComparer.Ordinal);
            if (!Directory.Exists(directory)) return configs;
            foreach (string file in Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                ValidateKey(key);
                T data = JsonUtility.FromJson<T>(File.ReadAllText(file));
                if (data == null) throw new InvalidDataException($"无法读取配置：{file}");
                configs.Add(key, data);
            }
            return configs;
        }
    }
}
