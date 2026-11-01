using Zelda.Simulation.Math;

namespace Zelda.Simulation.Components
{
    /// <summary>参与固定逻辑帧模拟的能力，不依赖 Actor 组件接口。</summary>
    public interface ISimulatedComp
    {
        /// <summary>执行一个逻辑帧，deltaTime 为固定逻辑步长。</summary>
        void Simulate(Fix64 deltaTime);
    }
}
