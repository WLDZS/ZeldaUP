using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zelda.Protocol;
using Zelda.Simulation.Configs;

/// <summary>配置的相对路径与资源引用；通过 Resources 加载，指纹在运行时计算。</summary>
public sealed class ConfigCatalog : ScriptableObject
{
    public const string ResourceName = "ConfigCatalog";

    [Serializable]
    public struct Entry
    {
        public string Path;
        public TextAsset Asset;
    }

    public Entry[] Entries = Array.Empty<Entry>();

    public string ComputeFingerprint()
    {
        return ConfigFingerprint.Compute(Entries.Select(entry =>
            new KeyValuePair<string, string>(entry.Path, entry.Asset.text)));
    }

    public Dictionary<string, ActorConfig> ReadActorConfigs()
    {
        return Entries.Where(entry => entry.Path.StartsWith("Actors/", StringComparison.Ordinal))
            .ToDictionary(entry => entry.Path, entry => JsonUtility.FromJson<ActorConfig>(entry.Asset.text), StringComparer.Ordinal);
    }
}
