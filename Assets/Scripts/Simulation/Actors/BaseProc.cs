#nullable enable
using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Actors
{
    /// <summary>游戏对象与系统工作对象共同的运行基础。</summary>
    public abstract class BaseProc
    {
        /// <summary>运行时编号；初始化完成并登记前为 0。</summary>
        public long Id { get; internal set; }
        internal Action? Removed;

        protected internal virtual void Init() { }
        protected internal virtual void Simulate(long frame, Fix64 deltaTime) { }
        protected internal virtual void Destroy() { }
    }
}
