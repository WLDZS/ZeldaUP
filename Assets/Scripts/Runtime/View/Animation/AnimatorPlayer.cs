using System;
using System.Collections.Generic;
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
    private static readonly int SkillActiveId = Animator.StringToHash("IsSkillPlaying");
    private static readonly int SkillResumeMovingId = Animator.StringToHash("SkillResumeMoving");
    private static readonly int WeaponDrawnId = Animator.StringToHash("WeaponDrawn");
    private static readonly int WeaponMoveAmountId = Animator.StringToHash("WeaponMoveAmount");
    private static readonly int UpperEmptyId = Animator.StringToHash("WeaponUpper.Empty");
    private static readonly int UpperIdleId = Animator.StringToHash("WeaponUpper.HoldIdle");
    private static readonly int UpperRunId = Animator.StringToHash("WeaponUpper.HoldRun");

    // 角色绑定与覆盖控制器
    private readonly Animator animator;
    private readonly CharacterAnimSet settings;
    private readonly RuntimeAnimatorController originalController;
    private readonly AnimatorOverrideController controller;
    private readonly Transform leftToe, rightToe;
    private readonly Dictionary<string, SkillPlayback> skillStates = new Dictionary<string, SkillPlayback>(StringComparer.Ordinal);
    private readonly int upperLayer;
    private readonly int spine1Layer, spine2Layer;

    private readonly struct SkillPlayback
    {
        public readonly int State, Layer, Phase;
        public readonly float ClipEnd;

        public SkillPlayback(CharacterAnimSet.SkillAnimationBinding binding)
        {
            State = Animator.StringToHash(binding.State);
            Phase = Animator.StringToHash("SkillTime_" + binding.Key);
            Layer = binding.Layer;
            ClipEnd = binding.ClipEndNormalized <= 0f ? 1f : binding.ClipEndNormalized;
        }
    }

    // 跨帧播放状态与释放标记
    private bool wasGrounded = true;
    private float previousVerticalSpeed;
    private string missingSkillKey;
    private bool weaponDrawn, upperSkillActive;
    private bool resumeMoving, isMoving, wasFullBody, hadSkill;
    private int lastSkillState, lastSkillLayer;
    private Vector3 upperWeight, upperWeightFrom, upperWeightTarget;
    private float upperWeightElapsed, upperWeightDuration;
    private bool disposed;

    public AnimatorPlayer(Animator animator, CharacterAnimSet settings, Transform leftToe, Transform rightToe)
    {
        var overrides = settings.CreateOverrides();
        this.animator = animator;
        this.settings = settings;
        this.leftToe = leftToe;
        this.rightToe = rightToe;
        if (settings.SkillAnimations != null)
            foreach (CharacterAnimSet.SkillAnimationBinding binding in settings.SkillAnimations)
                skillStates.Add(binding.Key, new SkillPlayback(binding));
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
            upperLayer = animator.GetLayerIndex("WeaponUpper");
            spine1Layer = animator.GetLayerIndex("WeaponSpine1");
            spine2Layer = animator.GetLayerIndex("WeaponSpine2");
            var floatParameters = new HashSet<int>();
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Float) floatParameters.Add(parameter.nameHash);
            foreach (var pair in skillStates)
            {
                if (pair.Value.Layer < 0 || pair.Value.Layer >= animator.layerCount
                    || !animator.HasState(pair.Value.Layer, pair.Value.State))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 的控制器层或状态不存在。");
                if (!floatParameters.Contains(pair.Value.Phase))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 缺少 Float 类型的独立相位参数。");
            }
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
        isMoving = frame.IsMoving;
        resumeMoving = frame.IsMoving || frame.HasMoveInput;
        if (skillStates.Count > 0) animator.SetBool(SkillResumeMovingId, resumeMoving);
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

    public void ApplyWeapon(bool drawn, float moveAmount)
    {
        weaponDrawn = drawn;
        if (upperLayer < 0) return;
        animator.SetBool(WeaponDrawnId, drawn);
        animator.SetFloat(WeaponMoveAmountId, Mathf.Clamp01(moveAmount));
    }

    /// <summary>各状态使用独立相位，回滚可定位进度，同时允许离开的状态完成混合。</summary>
    public void ApplySkill(string key, float normalizedTime, float deltaTime, bool snap)
    {
        SkillPlayback playback = default;
        bool active = !string.IsNullOrEmpty(key) && skillStates.TryGetValue(key, out playback);
        bool fullBody = active && playback.Layer == 0;
        bool upper = active && upperLayer >= 0 && playback.Layer == upperLayer;
        if (wasFullBody && !fullBody) animator.ResetTrigger(JumpId);
        wasFullBody = fullBody;
        if (skillStates.Count > 0) animator.SetBool(SkillActiveId, fullBody);
        if (upperLayer >= 0)
        {
            float duration = resumeMoving ? settings.WeaponMoveBlendTime : settings.WeaponWaitBlendTime;
            if (upperSkillActive && !upper)
            {
                int destination = !fullBody && weaponDrawn ? (isMoving ? UpperRunId : UpperIdleId) : UpperEmptyId;
                if (snap || duration <= 0f) animator.Play(destination, upperLayer, 0f);
                else animator.CrossFadeInFixedTime(destination, duration, upperLayer);
            }
            upperSkillActive = upper;
            // 原版右臂组的脊柱权重映射到独立同步层，是 Unity 中的近似实现。
            Vector3 target = fullBody ? Vector3.zero : upper ? Vector3.one
                : weaponDrawn ? new Vector3(1f, 0.125f, 0.25f) : Vector3.zero;
            if (target != upperWeightTarget)
            {
                upperWeightFrom = upperWeight;
                upperWeightTarget = target;
                upperWeightElapsed = 0f;
                upperWeightDuration = duration;
            }
            if (snap || fullBody || upperWeightDuration <= 0f) upperWeight = target;
            else
            {
                upperWeightElapsed += Mathf.Max(0f, deltaTime);
                upperWeight = Vector3.Lerp(upperWeightFrom, target, upperWeightElapsed / upperWeightDuration);
            }
            animator.SetLayerWeight(upperLayer, upperWeight.x);
            if (spine1Layer >= 0) animator.SetLayerWeight(spine1Layer, upperWeight.y);
            if (spine2Layer >= 0) animator.SetLayerWeight(spine2Layer, upperWeight.z);
        }
        if (active)
        {
            missingSkillKey = null;
            float phase = Mathf.Clamp01(normalizedTime) * playback.ClipEnd;
            animator.SetFloat(playback.Phase, phase);
            if (snap || !hadSkill || lastSkillState != playback.State || lastSkillLayer != playback.Layer)
                animator.Play(playback.State, playback.Layer, phase);
            hadSkill = true;
            lastSkillState = playback.State;
            lastSkillLayer = playback.Layer;
        }
        else
        {
            hadSkill = false;
            if (!string.IsNullOrEmpty(key) && missingSkillKey != key)
            {
                missingSkillKey = key;
                Debug.LogWarning($"动画配置 {settings.name} 未绑定技能动画：{key}。", animator);
            }
        }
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
