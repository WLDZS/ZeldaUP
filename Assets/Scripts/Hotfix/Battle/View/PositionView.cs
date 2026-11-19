using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;

/// <summary>将逻辑位置平滑显示到当前 GameObject，不把显示结果写回模拟层。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class PositionView : ActorView
{
    [SerializeField, Min(0f), InspectorName("位置平滑时间（秒）")]
    [Tooltip("越小越跟手，越大越平滑；设为 0 时直接同步逻辑位置。")]
    private float smoothTime = 0.04f;

    private TransformComp _logicTransform;

    public override void Init(ActorBase actor)
    {
        _logicTransform = actor.Components.Get<TransformComp>();
        base.Init(actor);
        SnapToLogic();
    }

    private void OnEnable()
    {
        SnapToLogic();
    }

    private void LateUpdate()
    {
        // GameObject 可以先创建，等待逻辑 Actor 就绪后再绑定。
        if (_logicTransform == null) return;

        Vector3 target = ReadLogicPosition();
        if (Timeline != null)
        {
            transform.position = target;
            return;
        }
        // 按经过的时间计算插值比例，让不同画面帧率下的平滑速度尽量一致。
        float alpha = smoothTime <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothTime);
        transform.position = Vector3.Lerp(transform.position, target, alpha);
    }

    /// <summary>立即对齐逻辑位置。出生、快照恢复时由 Init 调用；传送后也可调用。</summary>
    public void SnapToLogic()
    {
        if (_logicTransform == null) return;
        transform.position = ReadLogicPosition();
    }

    private Vector3 ReadLogicPosition()
    {
        if (Timeline != null) return Timeline.Current.Position;
        var position = _logicTransform.Position;
        return new Vector3(position.X.ToFloat(), position.Y.ToFloat(), position.Z.ToFloat());
    }
}
