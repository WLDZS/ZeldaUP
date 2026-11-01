using Zelda.Simulation.Actors;

namespace Zelda.Simulation.Components
{
    /// <summary>游戏逻辑组件的基础类型。</summary>
    public abstract class GameCompBase : IActorComp
    {
        public virtual void Init(ActorBase actor)
        {
        }

        public virtual void PostInit(ActorBase actor)
        {
        }
    }
}
