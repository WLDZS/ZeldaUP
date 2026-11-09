using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;

/// <summary>已按编辑器落地结果量化的可拾取武器，显示共享位姿，不运行客户端自由刚体。</summary>
[DisallowMultipleComponent]
public sealed class WorldWeaponView : ActorView, IResettableActorView
{
    private TransformComp pose;

    public override void Init(ActorBase actor)
    {
        pose = actor.Components.Get<TransformComp>();
        base.Init(actor);
        ResetPresentation();
    }

    public void ResetPresentation()
    {
        var p = pose.Position;
        var q = pose.Rotation;
        transform.SetPositionAndRotation(new Vector3(p.X.ToFloat(), p.Y.ToFloat(), p.Z.ToFloat()),
            new Quaternion(q.X.ToFloat(), q.Y.ToFloat(), q.Z.ToFloat(), q.W.ToFloat()));
    }
}
