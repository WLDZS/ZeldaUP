using System;
using UnityEngine;
using UnityEngine.Serialization;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;

/// <summary>通过 ActorView 绑定 Actor，将逻辑状态交给独立动画状态与 Animator 播放器。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class PlayerAnimView : ActorView, IDisposable
{
    // 动画资源与模型引用
    [SerializeField, InspectorName("模型 Animator")]
    private Animator animator;

    [SerializeField, InspectorName("模型朝向节点")]
    [Tooltip("拖入角色根对象下的模型节点；CameraTarget 应与它分开。")]
    private Transform visualRoot;

    [SerializeField, InspectorName("左脚趾")]
    private Transform leftToe;

    [SerializeField, InspectorName("右脚趾")]
    private Transform rightToe;

    [SerializeField, FormerlySerializedAs("settings"), InspectorName("角色动画配置")]
    private CharacterAnimSet animationSet;

    // 逻辑组件引用
    private PlayerComp _player;
    private PlayerMoveComp _movement;
    private InputStateComp _input;
    private TransformComp _logicTransform;

    // 角色独立的播放状态
    private PlayerAnimState _state;
    private AnimatorPlayer _animationPlayer;

    public override void Init(ActorBase actor)
    {
        _player = actor.Components.Get<PlayerComp>();
        _movement = actor.Components.Get<PlayerMoveComp>();
        _input = actor.Components.Get<InputStateComp>();
        _logicTransform = actor.Components.Get<TransformComp>();

        // 覆盖控制器属于当前角色；重复绑定同一配置时复用，不修改共享资源。
        if (_animationPlayer == null || !_animationPlayer.IsBoundTo(animator, animationSet))
        {
            _animationPlayer?.Dispose();
            _animationPlayer = new AnimatorPlayer(animator, animationSet, leftToe, rightToe);
        }
        else _animationPlayer.RefreshClips();
        _state = new PlayerAnimState(animationSet);
        base.Init(actor);
        // 快照已经恢复速度；立即更新参数和朝向，随后 Animator 自行进入对应状态。
        UpdatePresentation(0f, true);
    }

    private void Update()
    {
        // 执行顺序在根的系统更新之后，Animator 的常规求值之前。
        if (_state == null) return;
        UpdatePresentation(Time.deltaTime, false);
    }

    private void UpdatePresentation(float deltaTime, bool snapFacing)
    {
        var logicVelocity = _movement.Velocity;
        var velocity = Timeline != null ? Timeline.Current.Velocity
            : new Vector3(logicVelocity.X.ToFloat(), logicVelocity.Y.ToFloat(), logicVelocity.Z.ToFloat());
        var planarVelocity = new Vector3(velocity.x, 0f, velocity.z);
        var rotation = _logicTransform.Rotation;
        var facingRotation = Timeline != null ? Timeline.Current.Rotation
            : new Quaternion(rotation.X.ToFloat(), rotation.Y.ToFloat(), rotation.Z.ToFloat(), rotation.W.ToFloat());
        // 读取最终模拟输入：可能是权威确认，也可能是客户端预测；不直接读取设备状态。
        var simulatedMoveDirection = Timeline != null ? Timeline.Current.MoveDirection
            : new Vector3(_input.MoveX.ToFloat(), 0f, _input.MoveZ.ToFloat());
        var frame = _state.Evaluate(planarVelocity, simulatedMoveDirection, facingRotation, _player.WalkSpeed.ToFloat(), _player.RunSpeed.ToFloat(),
            visualRoot.rotation, deltaTime, snapFacing, Timeline != null ? Timeline.Current.IsGrounded : _movement.IsGrounded, velocity.y);
        if (snapFacing || deltaTime > 0f)
            visualRoot.rotation = frame.FacingRotation;
        _animationPlayer.Apply(frame, deltaTime);
    }

    public void Dispose()
    {
        _state = null;
        _animationPlayer?.Dispose();
        _animationPlayer = null;
    }

    private void OnDestroy() => Dispose();
}
