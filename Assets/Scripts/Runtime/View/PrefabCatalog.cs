using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Unity 表现层的资源对照表；由编辑器根据 Actor 配置生成，随客户端一起打包。</summary>
public sealed class PrefabCatalog : ScriptableObject
{
    public const string ResourceName = "ActorPrefabs";

    [Serializable]
    public struct Entry
    {
        public string Key;
        public GameObject Prefab;
    }

    public Entry[] Entries = Array.Empty<Entry>();

    public GameObject Get(string key)
    {
        foreach (Entry entry in Entries)
            if (entry.Key == key) return entry.Prefab;

        throw new KeyNotFoundException($"Actor 预制体未登记：{key}");
    }
}
