#nullable enable
using System;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Actors
{
    /// <summary>世界中游戏对象的基础类型。</summary>
    public abstract class ActorBase : BaseProc
    {
        public ActorComponentSet Components { get; } = new();
        public string ConfigKey { get; internal set; } = "";
        public Zelda.Simulation.World.SimulationWorld? World { get; internal set; }

        /// <summary>组件装配和配置完成后调用一次，两个阶段均完成后才可开始模拟。</summary>
        protected internal override void Init()
        {
            foreach (IActorComp component in Components.Ordered)
                component.Init(this);

            foreach (IActorComp component in Components.Ordered)
                component.PostInit(this);
        }

        protected internal override void Simulate(long frame, Fix64 deltaTime)
        {
            foreach (IActorComp component in Components.Ordered)
                if (component is ISimulatedComp simulated) simulated.Simulate(deltaTime);
        }

        protected internal override void Destroy()
        {
            for (int i = Components.Ordered.Count - 1; i >= 0; i--)
                if (Components.Ordered[i] is IDisposable resource) resource.Dispose();
        }
    }
}
