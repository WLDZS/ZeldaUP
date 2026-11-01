using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Simulation
{
    /// <summary>进入 Play 和打包前，将 Actor 配置中的资源标识转换为可打包的 Unity 引用。</summary>
    [InitializeOnLoad]
    public static class PrefabCatalogBuilder
    {
        public const string AssetPath = "Assets/Resources/" + PrefabCatalog.ResourceName + ".asset";

        static PrefabCatalogBuilder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            try { Build(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.isPlaying = false;
            }
        }

        public static PrefabCatalog Build()
        {
            string directory = ConfigBuildProcessor.ConfigDirectory + "/Actors";
            var prefabs = new SortedDictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(directory, "*.json", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                var config = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(file));
                foreach (ComponentConfig component in config.Components)
                {
                    if (component.Type != nameof(PrefabComp)) continue;
                    string key = component.Prefab?.PrefabKey ?? "";
                    string path = AssetDatabase.GUIDToAssetPath(key);
                    // 兼容面板曾支持的 Assets/... 路径，新配置统一使用 GUID。
                    if (string.IsNullOrEmpty(path)) path = key;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
                        throw new InvalidOperationException($"{file} 的预制体不存在，请在 Actor 配置面板重新选择：{key}");
                    prefabs[key] = prefab;
                }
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
