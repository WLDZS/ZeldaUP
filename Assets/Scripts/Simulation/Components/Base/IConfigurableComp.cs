using Zelda.Simulation.Configs;

namespace Zelda.Simulation.Components
{
    /// <summary>在 Init/PostInit 之前应用静态配置；组件工厂通过接口调用，不反射写字段。</summary>
    public interface IConfigurableComp
    {
        void ApplyConfig(ComponentConfig config);
    }
}
