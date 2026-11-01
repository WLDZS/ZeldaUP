using UnityEngine;
using Zelda.Simulation.Actors;

/// <summary>Unity 表现脚本的基类，关联一个已创建的逻辑 Actor。</summary>
public abstract class ActorView : MonoBehaviour
{
    public ActorBase Actor { get; private set; }

    /// <summary>远端玩家使用确认帧的表现时间线；本地玩家直接读取预测状态。</summary>
    public ActorViewTimeline Timeline { get; internal set; }

    /// <summary>Actor 装配、初始化完成后，由表现对象的创建方调用。</summary>
    public virtual void Init(ActorBase actor)
    {
        Actor = actor;
    }
}
