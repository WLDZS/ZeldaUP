using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zelda.Editor.Catalogs;
using Zelda.Editor.Skills;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Skills;

namespace Zelda.Editor.Items
{
    /// <summary>物品与武器定义的共享 JSON 入口；配置键使用无扩展名的文件名。</summary>
    public static class ItemConfigFiles
    {
        public static string ItemsDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Items");
        public static string WeaponsDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Weapons");

        public static Dictionary<string, ItemConfigData> LoadItems() => Load<ItemConfigData>(ItemsDirectory);
        public static Dictionary<string, WeaponDefinitionData> LoadWeapons() => Load<WeaponDefinitionData>(WeaponsDirectory);
        public static ItemLibrary LoadLibrary(SkillLibrary skills = null) => BuildLibrary(skills: skills);

        public static ItemLibrary BuildLibrary(IDictionary<string, ItemConfigData> items = null,
            IDictionary<string, WeaponDefinitionData> weapons = null, SkillLibrary skills = null)
        {
            items ??= LoadItems();
            weapons ??= LoadWeapons();
            skills ??= SkillConfigFiles.BuildLibrary(SkillConfigFiles.LoadSkills(), SkillConfigFiles.LoadGraphs());
            foreach (string key in items.Keys) SkillConfigFiles.ValidateKey(key);
            foreach (string key in weapons.Keys) SkillConfigFiles.ValidateKey(key);
            ValidateAssets(weapons.Values);
            return new ItemLibrary(
                items.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => entry.Value.ToConfig(entry.Key)),
                weapons.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => entry.Value.ToConfig(entry.Key)), skills);
        }

        public static void ValidateAssets(IEnumerable<WeaponDefinitionData> weapons)
        {
            foreach (var weapon in weapons)
            {
                if (weapon == null) throw new InvalidDataException("武器配置不能为空。");
                string path = AssetDatabase.GUIDToAssetPath(weapon.PrefabKey ?? "");
                var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                    || prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
                    throw new InvalidDataException($"武器装备预制体 GUID 无效：{weapon.PrefabKey}");
                if (prefab.GetComponent<EquippedWeaponView>() == null)
                    throw new InvalidDataException($"武器装备预制体缺少 EquippedWeaponView：{weapon.PrefabKey}");
            }
        }

        public static void ValidateActorItems(IEnumerable<ActorConfig> actors, ItemLibrary library)
        {
            foreach (var actor in actors)
            {
                if (actor?.Components == null) throw new InvalidDataException("Actor 配置缺少组件列表。");
                foreach (var component in actor.Components)
                {
                    if (component == null) throw new InvalidDataException("Actor 配置包含空组件。");
                    if (component.Type == nameof(ItemComp))
                    {
                        string key = component.Item?.ItemKey;
                        if (string.IsNullOrWhiteSpace(key) || !library.Configs.ContainsKey(key))
                            throw new InvalidDataException($"地面物品引用的 ItemKey 不存在：{key}");
                    }
                }
            }
        }

        private static Dictionary<string, T> Load<T>(string directory) where T : class
        {
            var result = new Dictionary<string, T>(StringComparer.Ordinal);
            if (!Directory.Exists(directory)) return result;
            foreach (string path in Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(value => value, StringComparer.Ordinal))
            {
                string key = Path.GetFileNameWithoutExtension(path);
                SkillConfigFiles.ValidateKey(key);
                T value = JsonUtility.FromJson<T>(File.ReadAllText(path));
                if (value == null) throw new InvalidDataException($"无法读取物品配置：{path}");
                result.Add(key, value);
            }
            return result;
        }
    }
}
