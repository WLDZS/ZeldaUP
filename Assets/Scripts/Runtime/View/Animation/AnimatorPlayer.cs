using System;
using UnityEngine;

/// <summary>每个角色独立拥有覆盖控制器；Controller 负责状态切换，本类只绑定片段并提交参数。</summary>
public sealed class AnimatorPlayer : IDisposable
{
    private static readonly int MovingId = Animator.StringToHash("IsMoving");
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int PlaybackId = Animator.StringToHash("PlaybackRate");
    private static readonly int TurnId = Animator.StringToHash("Turn");
    private static readonly int GroundedId = Animator.StringToHash("IsGrounded");
    private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");

    private readonly Animator animator;
    private readonly CharacterAnimSet settings;
    private readonly RuntimeAnimatorController originalController;
    private readonly AnimatorOverrideController controller;
    private bool disposed;

    public AnimatorPlayer(Animator animator, CharacterAnimSet settings)
    {
        var overrides = settings.CreateOverrides();
        this.animator = animator;
        this.settings = settings;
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
        if (deltaTime > 0f && settings.TurnDampingTime > 0f)
            animator.SetFloat(TurnId, frame.Turn, settings.TurnDampingTime, deltaTime);
        else animator.SetFloat(TurnId, frame.Turn);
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
