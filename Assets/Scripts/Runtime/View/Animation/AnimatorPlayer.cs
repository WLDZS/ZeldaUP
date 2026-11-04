using System;
using UnityEngine;

/// <summary>每个角色独立拥有覆盖控制器；Controller 负责状态切换，本类只绑定片段并提交参数。</summary>
public sealed class AnimatorPlayer : IDisposable
{
    // 移动与转弯参数标识
    private static readonly int MovingId = Animator.StringToHash("IsMoving");
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int PlaybackId = Animator.StringToHash("PlaybackRate");
    private static readonly int TurnId = Animator.StringToHash("Turn");

    // 起跳参数标识
    private static readonly int GroundedId = Animator.StringToHash("IsGrounded");
    private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int TakeoffSpeedId = Animator.StringToHash("TakeoffSpeed");
    private static readonly int TakeoffFootId = Animator.StringToHash("TakeoffFoot");

    // 落地参数标识
    private static readonly int LandToMoveId = Animator.StringToHash("LandToMove");
    private static readonly int LandSpeedId = Animator.StringToHash("LandSpeed");
    private static readonly int LandFootId = Animator.StringToHash("LandFoot");

    // 角色绑定与覆盖控制器
    private readonly Animator animator;
    private readonly CharacterAnimSet settings;
    private readonly RuntimeAnimatorController originalController;
    private readonly AnimatorOverrideController controller;
    private readonly Transform leftToe, rightToe;

    // 跨帧播放状态与释放标记
    private bool wasGrounded = true;
    private float previousVerticalSpeed;
    private bool disposed;

    public AnimatorPlayer(Animator animator, CharacterAnimSet settings, Transform leftToe, Transform rightToe)
    {
        var overrides = settings.CreateOverrides();
        this.animator = animator;
        this.settings = settings;
        this.leftToe = leftToe;
        this.rightToe = rightToe;
        originalController = animator.runtimeAnimatorController;
        controller = new AnimatorOverrideController(settings.BaseController)
        {
            name = settings.name + " (Instance)",
            hideFlags = HideFlags.DontSave
        };
        try
        {
            controller.ApplyOverrides(overrides);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool IsBoundTo(Animator target, CharacterAnimSet configuration) => !disposed
        && animator == target && settings == configuration
        && controller.runtimeAnimatorController == configuration.BaseController
        && animator.runtimeAnimatorController == controller;

    public void RefreshClips()
    {
        controller.ApplyOverrides(settings.CreateOverrides());
    }

    public void Apply(PlayerAnimState.Frame frame, float deltaTime)
    {
        animator.SetBool(MovingId, frame.IsMoving);
        animator.SetFloat(SpeedId, frame.Speed);
        animator.SetFloat(PlaybackId, frame.PlaybackRate);
        animator.SetBool(GroundedId, frame.IsGrounded);
        animator.SetFloat(VerticalSpeedId, frame.VerticalSpeed);
        bool jumpStarted = !frame.IsGrounded && frame.VerticalSpeed > 0f && (wasGrounded || previousVerticalSpeed <= 0f);
        if (jumpStarted)
        {
            animator.SetFloat(TakeoffSpeedId, frame.Speed);
            animator.SetFloat(TakeoffFootId, SelectFoot());
            animator.SetTrigger(JumpId);
        }
        if (frame.IsGrounded)
        {
            animator.ResetTrigger(JumpId);
            if (!wasGrounded)
            {
                animator.SetBool(LandToMoveId, frame.HasMoveInput);
                animator.SetFloat(LandSpeedId, frame.Speed);
                animator.SetFloat(LandFootId, SelectFoot());
            }
        }
        wasGrounded = frame.IsGrounded;
        previousVerticalSpeed = frame.VerticalSpeed;
        if (deltaTime > 0f && settings.TurnDampingTime > 0f)
            animator.SetFloat(TurnId, frame.Turn, settings.TurnDampingTime, deltaTime);
        else animator.SetFloat(TurnId, frame.Turn);
    }

    private float SelectFoot()
    {
        // 原版左右脚判定方向尚未确证；当前按模型局部 Z 领先的一侧选择，0 左、1 右。
        Transform model = animator.transform;
        return model.InverseTransformPoint(leftToe.position).z >= model.InverseTransformPoint(rightToe.position).z ? 0f : 1f;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (animator != null && animator.runtimeAnimatorController == controller)
            animator.runtimeAnimatorController = originalController;
        if (controller != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(controller);
            else UnityEngine.Object.DestroyImmediate(controller);
        }
    }

}
