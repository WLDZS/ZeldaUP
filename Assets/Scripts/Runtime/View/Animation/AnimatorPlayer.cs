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
    private static readonly int WeaponKindId = Animator.StringToHash("WeaponKind");
    private static readonly int SkillMoveAmountId = Animator.StringToHash("SkillMoveAmount");
    private static readonly int SkillMoveAngleId = Animator.StringToHash("SkillMoveAngle");

    // 角色绑定与覆盖控制器
    private readonly Animator animator;
    private readonly CharacterAnimSet settings;
    private readonly RuntimeAnimatorController originalController;
    private readonly AnimatorOverrideController controller;
    private readonly Transform leftToe, rightToe;
    private readonly Dictionary<string, SkillPlayback> skillStates = new Dictionary<string, SkillPlayback>(StringComparer.Ordinal);
    private readonly int upperLayer;
    private readonly int upperEmptyId, upperIdleId, upperRunId;
    private readonly WeaponLayerState[] weaponLayers;
    private readonly bool hasSkillMoveAmount, hasSkillMoveAngle;

    private sealed class WeaponLayerState
    {
        public int Index;
        public string Name;
        public float Hold, Skill, Weight, From, Target;
        public Zelda.Simulation.Configs.WeaponKind[] Kinds;
        public bool AppliesToKind = true;
    }

    private readonly struct SkillPlayback
    {
        public readonly int State, Layer, Phase;
        public readonly int ExitUpperState, ExitUpperLayer;
        public readonly int MovingState, MovingLayer, AfterMovingState, MovingPhase, AfterMovingPhase;
        public readonly float ClipEnd, EntryBlendTime, MovingLoopCycles, MovingInputThreshold, AfterMovingLoopCycles;
        public readonly float MovingEntryBlendTime;
        public readonly CharacterAnimSet.SkillLayerWeight[] LayerWeights;
        public readonly float LoopCycles;
        public readonly bool Loop;

        public SkillPlayback(CharacterAnimSet.SkillAnimationBinding binding)
        {
            State = Animator.StringToHash(binding.State);
            Phase = Animator.StringToHash("SkillTime_" + binding.Key);
            Layer = binding.Layer;
            ExitUpperState = string.IsNullOrEmpty(binding.ExitUpperState) ? 0 : Animator.StringToHash(binding.ExitUpperState);
            ExitUpperLayer = binding.ExitUpperLayer;
            ClipEnd = binding.ClipEndNormalized <= 0f ? 1f : binding.ClipEndNormalized;
            EntryBlendTime = binding.EntryBlendTime;
            MovingEntryBlendTime = binding.MovingEntryBlendTime > 0f ? binding.MovingEntryBlendTime : binding.EntryBlendTime;
            LayerWeights = binding.LayerWeights;
            Loop = binding.Loop;
            MovingState = string.IsNullOrEmpty(binding.MovingState) ? 0 : Animator.StringToHash(binding.MovingState);
            MovingLayer = binding.MovingLayer;
            MovingLoopCycles = binding.MovingLoopCycles;
            MovingInputThreshold = binding.MovingInputThreshold;
            AfterMovingState = string.IsNullOrEmpty(binding.AfterMovingState) ? 0 : Animator.StringToHash(binding.AfterMovingState);
            AfterMovingLoopCycles = binding.AfterMovingLoopCycles;
            MovingPhase = binding.MovingLoopCycles > 0f ? Animator.StringToHash("SkillMoveTime_" + binding.Key) : Phase;
            AfterMovingPhase = binding.AfterMovingLoopCycles > 0f ? Animator.StringToHash("SkillAfterMoveTime_" + binding.Key) : Phase;
            LoopCycles = 1f;
        }

        public SkillPlayback(SkillPlayback source, int state, int layer, int phase, float loopCycles, float? entryBlendTime = null)
        {
            State = state; Layer = layer; Phase = phase; ClipEnd = source.ClipEnd;
            ExitUpperState = source.ExitUpperState; ExitUpperLayer = source.ExitUpperLayer;
            EntryBlendTime = entryBlendTime ?? source.EntryBlendTime;
            MovingEntryBlendTime = source.MovingEntryBlendTime;
            LayerWeights = source.LayerWeights;
            Loop = source.Loop || loopCycles > 0f;
            MovingState = source.MovingState; MovingLayer = source.MovingLayer;
            MovingLoopCycles = source.MovingLoopCycles; MovingInputThreshold = source.MovingInputThreshold;
            AfterMovingState = source.AfterMovingState; AfterMovingLoopCycles = source.AfterMovingLoopCycles;
            MovingPhase = source.MovingPhase; AfterMovingPhase = source.AfterMovingPhase;
            LoopCycles = loopCycles > 0f ? loopCycles : 1f;
        }

        public float Weight(string layer, float fallback)
        {
            foreach (var weight in LayerWeights ?? Array.Empty<CharacterAnimSet.SkillLayerWeight>())
                if (weight.Layer == layer) return weight.Weight;
            return fallback;
        }
    }

    // 跨帧播放状态与释放标记
    private bool wasGrounded = true;
    private float previousVerticalSpeed;
    private string missingSkillKey;
    private bool weaponDrawn, upperSkillActive;
    private bool resumeMoving, isMoving, wasFullBody, hadSkill;
    private float skillMoveAmount;
    private SkillPlayback lastSkill;
    private int fadingExitLayer = -1;
    private bool finishingExitCover;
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
            upperLayer = string.IsNullOrEmpty(settings.WeaponLayer) ? -1 : animator.GetLayerIndex(settings.WeaponLayer);
            var configuredLayers = settings.WeaponLayerWeights ?? Array.Empty<CharacterAnimSet.WeaponLayerWeight>();
            weaponLayers = new WeaponLayerState[configuredLayers.Length];
            if (!string.IsNullOrEmpty(settings.WeaponLayer) && upperLayer <= 0)
                throw new InvalidOperationException($"武器动画层不存在或为基础层：{settings.WeaponLayer}。");
            for (int i = 0; i < configuredLayers.Length; i++)
            {
                var binding = configuredLayers[i];
                int index = animator.GetLayerIndex(binding.Layer);
                if (index <= 0)
                    throw new InvalidOperationException($"武器动画层不存在或为基础层：{binding.Layer}。");
                weaponLayers[i] = new WeaponLayerState
                { Index = index, Name = binding.Layer, Hold = binding.HoldWeight, Skill = binding.SkillWeight, Kinds = binding.Kinds };
            }
            upperEmptyId = Animator.StringToHash(settings.WeaponEmptyState ?? "");
            upperIdleId = Animator.StringToHash(settings.WeaponIdleState ?? "");
            upperRunId = Animator.StringToHash(settings.WeaponMovingState ?? "");
            if (upperLayer >= 0 && (!animator.HasState(upperLayer, upperEmptyId) || !animator.HasState(upperLayer, upperIdleId)
                || !animator.HasState(upperLayer, upperRunId)))
                throw new InvalidOperationException("武器主层的空姿态、待机或移动状态不存在。");
            var floatParameters = new HashSet<int>();
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Float) floatParameters.Add(parameter.nameHash);
            hasSkillMoveAmount = floatParameters.Contains(SkillMoveAmountId);
            hasSkillMoveAngle = floatParameters.Contains(SkillMoveAngleId);
            foreach (var pair in skillStates)
            {
                if (pair.Value.Layer >= animator.layerCount
                    || !animator.HasState(pair.Value.Layer, pair.Value.State))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 的控制器层或状态不存在。");
                if (!floatParameters.Contains(pair.Value.Phase))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 缺少 Float 类型的独立相位参数。");
                if (pair.Value.MovingState != 0 && (pair.Value.MovingLayer >= animator.layerCount
                    || !animator.HasState(pair.Value.MovingLayer, pair.Value.MovingState)))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 的移动状态或控制器层不存在。");
                if (pair.Value.ExitUpperState != 0 && (pair.Value.ExitUpperLayer >= animator.layerCount
                    || Array.FindIndex(weaponLayers, layer => layer.Index == pair.Value.ExitUpperLayer) < 0
                    || !animator.HasState(pair.Value.ExitUpperLayer, pair.Value.ExitUpperState)))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 的退出上身状态或控制器层不存在。");
                if (pair.Value.AfterMovingState != 0 && !animator.HasState(pair.Value.Layer, pair.Value.AfterMovingState))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 的移动后停步状态不存在。");
                if ((pair.Value.MovingState != 0 && pair.Value.MovingLoopCycles > 0f && !floatParameters.Contains(pair.Value.MovingPhase))
                    || (pair.Value.AfterMovingState != 0 && pair.Value.AfterMovingLoopCycles > 0f && !floatParameters.Contains(pair.Value.AfterMovingPhase)))
                    throw new InvalidOperationException($"技能动画 {pair.Key} 的移动或停步状态缺少 Float 相位参数。");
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
        Vector3 localMove = Quaternion.Inverse(frame.FacingRotation) * frame.MoveDirection;
        skillMoveAmount = Mathf.Clamp01(new Vector2(localMove.x, localMove.z).magnitude);
        if (hasSkillMoveAmount) animator.SetFloat(SkillMoveAmountId, skillMoveAmount);
        if (hasSkillMoveAngle) animator.SetFloat(SkillMoveAngleId, -Mathf.Atan2(localMove.x, localMove.z) * Mathf.Rad2Deg);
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

    public void ApplyWeapon(bool drawn, float moveAmount, Zelda.Simulation.Configs.WeaponKind kind = default)
    {
        weaponDrawn = drawn;
        if (upperLayer < 0) return;
        animator.SetBool(WeaponDrawnId, drawn);
        animator.SetFloat(WeaponMoveAmountId, Mathf.Clamp01(moveAmount));
        animator.SetFloat(WeaponKindId, (float)kind);
        foreach (var layer in weaponLayers)
            layer.AppliesToKind = layer.Kinds == null || layer.Kinds.Length == 0 || Array.IndexOf(layer.Kinds, kind) >= 0;
    }

    /// <summary>各状态使用独立相位，回滚可定位进度，同时允许离开的状态完成混合。</summary>
    public void ApplySkill(string key, float normalizedTime, float deltaTime, bool snap, float loopNormalizedTime = -1f,
        bool hadMoveInput = false)
    {
        SkillPlayback playback = default;
        bool active = !string.IsNullOrEmpty(key) && skillStates.TryGetValue(key, out playback);
        if (active)
        {
            bool moving = playback.MovingInputThreshold > 0f
                ? hadMoveInput && skillMoveAmount > playback.MovingInputThreshold : resumeMoving;
            if (moving && playback.MovingState != 0)
                playback = new SkillPlayback(playback, playback.MovingState, playback.MovingLayer, playback.MovingPhase, playback.MovingLoopCycles, playback.MovingEntryBlendTime);
            else if (!moving && hadMoveInput && playback.AfterMovingState != 0)
                playback = new SkillPlayback(playback, playback.AfterMovingState, playback.Layer, playback.AfterMovingPhase, playback.AfterMovingLoopCycles);
        }
        // 新技能与快照直接接管表现，不能让上一技能的退出上身遮住新动作。
        if (fadingExitLayer >= 0 && (active || snap || !weaponDrawn))
        {
            foreach (WeaponLayerState layer in weaponLayers)
                if (layer.Index == fadingExitLayer)
                {
                    layer.Weight = layer.From = layer.Target = 0f;
                    animator.SetLayerWeight(layer.Index, 0f);
                    break;
                }
            fadingExitLayer = -1;
            finishingExitCover = false;
        }
        bool fullBody = active && playback.Layer == 0;
        bool upper = false;
        if (active && !fullBody)
            foreach (WeaponLayerState layer in weaponLayers)
                if (playback.Layer == layer.Index) { upper = true; break; }
        bool enteringUpper = upper && (!upperSkillActive || lastSkill.Layer != playback.Layer || lastSkill.State != playback.State);
        bool upperWasInactive = upper && animator.GetLayerWeight(playback.Layer) <= 0f;
        bool transferUpperPose = !snap && upper && hadSkill && lastSkill.Layer == 0
            && lastSkill.ExitUpperState != 0 && lastSkill.ExitUpperLayer == playback.Layer && lastSkill.Phase == playback.Phase;
        if (wasFullBody && !fullBody) animator.ResetTrigger(JumpId);
        wasFullBody = fullBody;
        if (skillStates.Count > 0) animator.SetBool(SkillActiveId, fullBody);
        if (upperLayer >= 0)
        {
            float duration = resumeMoving ? settings.WeaponMoveBlendTime : settings.WeaponWaitBlendTime;
            if (enteringUpper && playback.EntryBlendTime > 0f) duration = playback.EntryBlendTime;
            int handoffLayer = -1;
            if (finishingExitCover && animator.GetLayerWeight(fadingExitLayer) >= .999f)
            {
                handoffLayer = fadingExitLayer;
                finishingExitCover = false;
            }
            if (hadSkill && !active && weaponDrawn && !snap)
            {
                if (lastSkill.Layer == 0 && lastSkill.ExitUpperState != 0)
                {
                    handoffLayer = lastSkill.ExitUpperLayer;
                    animator.Play(lastSkill.ExitUpperState, handoffLayer, animator.GetFloat(lastSkill.Phase));
                }
                else if (upperSkillActive && lastSkill.Layer != upperLayer
                    && Array.Find(weaponLayers, layer => layer.Index == lastSkill.Layer).Target >= .999f)
                {
                    if (animator.GetLayerWeight(lastSkill.Layer) >= .999f) handoffLayer = lastSkill.Layer;
                    else
                    {
                        // 拔刀末段刚起步时先连续完成原淡入，不能把未满权重的上身突然升至1。
                        fadingExitLayer = lastSkill.Layer;
                        finishingExitCover = true;
                    }
                }
            }
            if (handoffLayer >= 0)
            {
                // 末姿先遮住完整上身；隐藏的Hold准备就绪后只淡出这一层，避免混入空手底层。
                int destination = isMoving ? upperRunId : upperIdleId;
                var current = animator.GetCurrentAnimatorStateInfo(upperLayer);
                if (current.fullPathHash != destination || animator.IsInTransition(upperLayer))
                {
                    var next = animator.GetNextAnimatorStateInfo(upperLayer);
                    float phase = current.fullPathHash == destination ? current.normalizedTime
                        : next.fullPathHash == destination ? next.normalizedTime : 0f;
                    animator.Play(destination, upperLayer, phase);
                }
                foreach (WeaponLayerState layer in weaponLayers)
                {
                    layer.Target = layer.AppliesToKind ? layer.Hold : 0f;
                    layer.Weight = layer.From = layer.Index == handoffLayer ? 1f : layer.Target;
                    animator.SetLayerWeight(layer.Index, layer.Weight);
                }
                upperWeightElapsed = 0f;
                upperWeightDuration = duration;
                fadingExitLayer = handoffLayer;
            }
            else if (upperSkillActive && !upper && !finishingExitCover)
            {
                int destination = !fullBody && weaponDrawn ? (isMoving ? upperRunId : upperIdleId) : upperEmptyId;
                if (snap || duration <= 0f) animator.Play(destination, upperLayer, 0f);
                else animator.CrossFadeInFixedTime(destination, duration, upperLayer);
            }
            upperSkillActive = upper;
            float TargetWeight(WeaponLayerState layer) => fullBody || !layer.AppliesToKind ? 0f
                : upper ? playback.Weight(layer.Name, layer.Skill)
                : finishingExitCover ? lastSkill.Weight(layer.Name, layer.Skill)
                : weaponDrawn ? layer.Hold : 0f;
            if (transferUpperPose)
            {
                // 全身转移动上身时已具备同相位末姿：直接交接覆盖，在状态之间做原进入混合。
                foreach (WeaponLayerState layer in weaponLayers)
                {
                    layer.Weight = layer.From = layer.Target = TargetWeight(layer);
                    animator.SetLayerWeight(layer.Index, layer.Weight);
                }
                upperWeightElapsed = upperWeightDuration = 0f;
            }
            bool changed = false;
            foreach (WeaponLayerState layer in weaponLayers)
            {
                float target = TargetWeight(layer);
                if (target != layer.Target) changed = true;
            }
            if (changed)
            {
                foreach (WeaponLayerState layer in weaponLayers)
                {
                    layer.From = layer.Weight;
                    layer.Target = TargetWeight(layer);
                }
                upperWeightElapsed = 0f;
                upperWeightDuration = duration;
            }
            if (!snap && !fullBody && upperWeightDuration > 0f)
                upperWeightElapsed += Mathf.Max(0f, deltaTime);
            foreach (WeaponLayerState layer in weaponLayers)
            {
                layer.Weight = snap || fullBody || upperWeightDuration <= 0f ? layer.Target
                    : Mathf.Lerp(layer.From, layer.Target, upperWeightElapsed / upperWeightDuration);
                animator.SetLayerWeight(layer.Index, layer.Weight);
            }
            if (!finishingExitCover && upperWeightElapsed >= upperWeightDuration) fadingExitLayer = -1;
        }
        if (active)
        {
            missingSkillKey = null;
            float phase = Mathf.Clamp01(normalizedTime) * playback.ClipEnd;
            if (playback.Loop)
            {
                float time = loopNormalizedTime >= 0f ? loopNormalizedTime : normalizedTime;
                phase = Mathf.Repeat(time * playback.LoopCycles, 1f) * playback.ClipEnd;
            }
            animator.SetFloat(playback.Phase, phase);
            if (snap || !hadSkill || lastSkill.State != playback.State || lastSkill.Layer != playback.Layer)
            {
                if (transferUpperPose)
                {
                    animator.Play(lastSkill.ExitUpperState, playback.Layer, phase);
                    animator.Update(0f);
                    animator.CrossFadeInFixedTime(playback.State, playback.EntryBlendTime, playback.Layer);
                }
                // 从空权重进入的上身层已按EntryBlendTime淡入，不再叠加第二次状态淡入。
                else if (!snap && hadSkill && lastSkill.Layer == playback.Layer && playback.EntryBlendTime > 0f
                    && !(enteringUpper && upperWasInactive))
                    animator.CrossFadeInFixedTime(playback.State, playback.EntryBlendTime, playback.Layer);
                else animator.Play(playback.State, playback.Layer, phase);
            }
            hadSkill = true;
            lastSkill = playback;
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
