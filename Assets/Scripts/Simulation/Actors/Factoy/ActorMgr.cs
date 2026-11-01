#nullable enable
using System;
using System.Collections.Generic;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;

namespace Zelda.Simulation.Actors
{
    /// <summary>按类名登记创建委托并装配 Actor，运行时管理交给 BaseProcMgr。</summary>
    public sealed class ActorMgr : Singleton<ActorMgr>
    {
        private readonly Dictionary<string, Func<ActorBase>> creators = new Dictionary<string, Func<ActorBase>>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, Func<ActorBase>> Creators => creators;
        public ComponentFactory ComponentFactory { get; } = new ComponentFactory();

        private ActorMgr()
        {
            Register(nameof(GameActor), () => new GameActor());
            ComponentFactory.RegisterAssembly(typeof(GameActor).Assembly);
        }

        public void Register(string className, Func<ActorBase> create) => creators.Add(className, create);

        /// <summary>
        /// 按 ClassName 创建和装配 Actor，交给 BaseProcMgr 初始化、编号和登记。
        /// 服务器、远端玩家使用默认参数；只有本地玩家启用 includeClientOnly。
        /// </summary>
        public ActorBase Create(ActorConfig config, bool includeClientOnly = false, long actorId = 0,
            string configKey = "", Zelda.Simulation.World.SimulationWorld? world = null)
        {
            config.ValidatePhysics();
            ActorBase actor = creators[config.ClassName]();
            actor.ConfigKey = configKey;
            actor.World = world;
            ComponentFactory.Assemble(actor, config.Components, includeClientOnly);
            return BaseProcMgr.Ins.Create(actor, actorId);
        }
    }
}
