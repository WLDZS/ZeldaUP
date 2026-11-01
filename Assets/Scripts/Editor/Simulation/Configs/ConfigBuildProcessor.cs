using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Zelda.Protocol;

namespace Zelda.Editor.Simulation
{
    /// <summary>维护配置的路径和资源引用清单；不计算指纹，也不复制 JSON。</summary>
    [InitializeOnLoad]
    public sealed class ConfigBuildProcessor : BuildPlayerProcessor
    {
        public const string ConfigDirectory = "Assets/Resources/Configs";
        private const string CatalogPath = "Assets/Resources/" + ConfigCatalog.ResourceName + ".asset";

        static ConfigBuildProcessor()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            try { BuildCatalog(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.isPlaying = false;
            }
        }

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            BuildCatalog();
            PrefabCatalogBuilder.Build();
        }

        public static ConfigCatalog BuildCatalog()
        {
            Physics.ScenePhysicsExporter.ExportLoadedScenes();
            var entries = ConfigFingerprint.GetFiles(ConfigDirectory).Select(file => new ConfigCatalog.Entry
            {
                Path = Path.GetRelativePath(ConfigDirectory, file).Replace('\\', '/'),
                Asset = AssetDatabase.LoadAssetAtPath<TextAsset>(file.Replace('\\', '/'))
            }).ToArray();

            var catalog = AssetDatabase.LoadAssetAtPath<ConfigCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ConfigCatalog>();
                catalog.Entries = entries;
                AssetDatabase.CreateAsset(catalog, CatalogPath);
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
