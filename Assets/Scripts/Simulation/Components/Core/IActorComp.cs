using Zelda.Simulation.Actors;

namespace Zelda.Simulation.Components
{
    /// <summary>Actor 逻辑组件的共同接口。</summary>
    public interface IActorComp
    {
        /// <summary>初始化组件自身状态，调用前应已添加全部组件并写入配置。</summary>
        void Init(ActorBase actor);

        /// <summary>全部组件 Init 完成后，查找并缓存所需的组件引用。</summary>
        void PostInit(ActorBase actor);
    }
}
