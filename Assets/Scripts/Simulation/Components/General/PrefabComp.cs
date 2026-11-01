using Zelda.Simulation.Configs;

namespace Zelda.Simulation.Components
{
    /// <summary>保存 Actor 对应的表现资源标识，由 Unity 表现层负责加载和实例化。</summary>
    [ActorComponent("预制体", Description = "保存 Prefab 资源标识。")]
    public class PrefabComp : GameCompBase, IConfigurableComp
    {
        public string PrefabKey { get; set; } = "";

        public void ApplyConfig(ComponentConfig config)
        {
            PrefabKey = config.Prefab?.PrefabKey ?? "";
        }
    }
}
