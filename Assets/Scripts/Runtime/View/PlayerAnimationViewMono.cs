using System;
using UnityEngine;
using UnityEngine.Serialization;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;

/// <summary>通过 ViewMono 绑定 Actor，将逻辑状态交给独立动画状态与 Animator 播放器。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class PlayerAnimationViewMono : ViewMono, IDisposable
{
    [SerializeField, InspectorName("模型 Animator")]
    private Animator animator;

    [SerializeField, InspectorName("模型朝向节点")]
    [Tooltip("拖入角色根对象下的模型节点；CameraTarget 应与它分开。")]
    private Transform visualRoot;

    [SerializeField, FormerlySerializedAs("settings"), InspectorName("角色动画配置")]
    private CharacterAnimationSet animationSet;

    private PlayerComponent _player;
    private PlayerMovementComponent _movement;
    private InputBlackboardComponent _input;
    private TransformComponent _logicTransform;
    private PlayerAnimationState _state;
    private AnimatorAnimationPlayer _animationPlayer;

    public override void Init(ActorBase actor)
    {
        _player = actor.Components.Get<PlayerComponent>();
        _movement = actor.Components.Get<PlayerMovementComponent>();
        _input = actor.Components.Get<InputBlackboardComponent>();
        _logicTransform = actor.Components.Get<TransformComponent>();

        // 覆盖控制器属于当前角色；重复绑定同一配置时复用，不修改共享资源。
        if (_animationPlayer == null || !_animationPlayer.IsBoundTo(animator, animationSet))
        {
            _animationPlayer?.Dispose();
            _animationPlayer = new AnimatorAnimationPlayer(animator, animationSet);
        }
        else _animationPlayer.RefreshClips();
        _state = new PlayerAnimationState(animationSet);
        base.Init(actor);
        // 快照已经恢复速度；立即更新参数和朝向，随后 Animator 自行进入对应状态。
        UpdatePresentation(0f, true);
    }

    private void Update()
    {
        // 执行顺序在 GameClient.Update 之后，Animator 的常规求值之前。
        if (_state == null) return;
        UpdatePresentation(Time.deltaTime, false);
    }

    private void UpdatePresentation(float deltaTime, bool snapFacing)
    {
        var velocity = _movement.Velocity;
        var planarVelocity = new Vector3(velocity.X.ToFloat(), 0f, velocity.Z.ToFloat());
        var rotation = _logicTransform.Rotation;
        var facingRotation = new Quaternion(rotation.X.ToFloat(), rotation.Y.ToFloat(), rotation.Z.ToFloat(), rotation.W.ToFloat());
        // 读取最终模拟输入：可能是权威确认，也可能是客户端预测；不直接读取设备状态。
        var simulatedMoveDirection = new Vector3(_input.MoveX.ToFloat(), 0f, _input.MoveZ.ToFloat());
        var frame = _state.Evaluate(planarVelocity, simulatedMoveDirection, facingRotation, _player.WalkSpeed.ToFloat(), _player.RunSpeed.ToFloat(),
            visualRoot.rotation, deltaTime, snapFacing);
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
