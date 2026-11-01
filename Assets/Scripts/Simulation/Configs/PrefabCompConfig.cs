using System;

namespace Zelda.Simulation.Configs
{
    /// <summary>Prefab 资源配置，两端只保存字符串，不依赖 Unity 对象。</summary>
    [Serializable]
    public sealed class PrefabCompConfig
    {
        /// <summary>配置面板保存预制体的资源 GUID；运行时由 Unity 表现层的资源映射解析。</summary>
        public string PrefabKey = "";
    }
}
