namespace Zelda.Simulation.Events
{
    /// <summary>RootProc 开始或恢复前的同步准备阶段；此时 IsRunning 为 false。</summary>
    public readonly struct SimulationStarting { }

    /// <summary>准备成功，IsRunning 已设为 true；所有启动事件返回后才允许推进逻辑帧。</summary>
    public readonly struct SimulationStarted { }

    /// <summary>模拟已暂停，IsRunning 为 false；世界数据和订阅关系保留。</summary>
    public readonly struct SimulationStopped { }
}
