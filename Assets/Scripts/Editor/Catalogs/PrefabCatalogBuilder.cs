using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Editor.Items;

namespace Zelda.Editor.Catalogs
{
    /// <summary>进入 Play 和打包前，将 Actor 配置中的资源标识转换为可打包的 Unity 引用。</summary>
    public static class PrefabCatalogBuilder
    {
        public const string AssetPath = "Assets/Resources/" + PrefabCatalog.ResourceName + ".asset";

        public static PrefabCatalog Build()
        {
            string directory = ConfigBuildProcessor.ConfigDirectory + "/Actors";
            var prefabs = new SortedDictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(directory, "*.json")
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                var config = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(file));
                foreach (CompConfig component in config.Components)
                {
                    if (component.Type != nameof(PrefabComp)) continue;
                    string key = component.Prefab?.PrefabKey ?? "";
                    string path = AssetDatabase.GUIDToAssetPath(key);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
                        throw new InvalidOperationException($"{file} 的预制体不存在，请在 Actor 配置面板重新选择：{key}");
                    prefabs[key] = prefab;
                }
            }
            var items = ItemConfigFiles.LoadItems().OrderBy(entry => entry.Key, StringComparer.Ordinal).ToArray();
            foreach (var entry in items)
            foreach (var weapon in entry.Value.ToConfig(entry.Key).Modules.OfType<WeaponItemModuleConfig>())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(weapon.PrefabKey));
                if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
                    throw new InvalidOperationException($"武器 {entry.Key} 的装备预制体不存在，请在 Item 配置面板重新选择：{weapon.PrefabKey}");
                if (prefab.GetComponent<EquippedWeaponView>() == null)
                    throw new InvalidOperationException($"武器 {entry.Key} 的装备预制体缺少 EquippedWeaponView：{weapon.PrefabKey}");
                prefabs[weapon.PrefabKey] = prefab;
            }
            foreach (var entry in items)
            foreach (var throwable in entry.Value.ToConfig(entry.Key).Modules.OfType<ThrowableItemModuleConfig>())
            {
                if (string.IsNullOrEmpty(throwable.PrefabKey)) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(throwable.PrefabKey));
                if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
                    throw new InvalidOperationException($"投掷物 {entry.Key} 的表现预制体不存在：{throwable.PrefabKey}");
                prefabs[throwable.PrefabKey] = prefab;
            }

            var entries = prefabs.Select(pair => new PrefabCatalog.Entry
                { Key = pair.Key, Prefab = pair.Value }).ToArray();
            var catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(AssetPath);
            if (catalog == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                    AssetDatabase.CreateFolder("Assets", "Resources");
                catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
                catalog.Entries = entries;
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }
            else if (!catalog.Entries.SequenceEqual(entries))
            {
                catalog.Entries = entries;
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            return catalog;
        }
    }
}
