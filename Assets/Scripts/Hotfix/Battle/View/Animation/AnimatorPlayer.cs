using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zelda.Simulation.Configs;

/// <summary>移动与持武器使用原混合图，动作按配置直接采样片段；整个表现图由所属 View 每帧求值一次。</summary>
public sealed class AnimatorPlayer : IDisposable
{
    private static readonly int MovingId = Animator.StringToHash("IsMoving");
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int PlaybackId = Animator.StringToHash("PlaybackRate");
    private static readonly int TurnId = Animator.StringToHash("Turn");
    private static readonly int GroundedId = Animator.StringToHash("IsGrounded");
    private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int TakeoffSpeedId = Animator.StringToHash("TakeoffSpeed");
    private static readonly int TakeoffFootId = Animator.StringToHash("TakeoffFoot");
    private static readonly int LandToMoveId = Animator.StringToHash("LandToMove");
    private static readonly int LandSpeedId = Animator.StringToHash("LandSpeed");
    private static readonly int LandFootId = Animator.StringToHash("LandFoot");
    private static readonly int SkillActiveId = Animator.StringToHash("IsSkillPlaying");
    private static readonly int WeaponDrawnId = Animator.StringToHash("WeaponDrawn");
    private static readonly int WeaponMoveAmountId = Animator.StringToHash("WeaponMoveAmount");
    private static readonly int WeaponKindId = Animator.StringToHash("WeaponKind");
    private static readonly int ThrowMoveBlendId = Animator.StringToHash("ThrowMoveBlend");
    private static readonly int ThrowMoveAngleId = Animator.StringToHash("ThrowMoveAngle");

    public readonly struct ActionPose
    {
        public readonly string Key;
        public readonly float Phase, LoopPhase;
        public readonly bool HadMoveInput;
        public readonly long ExecutionId, StartFrame;

        public ActionPose(string key, float phase, float loopPhase = -1f, bool hadMoveInput = false,
            long executionId = 0, long startFrame = 0)
        {
            Key = key;
            Phase = phase;
            LoopPhase = loopPhase;
            HadMoveInput = hadMoveInput;
            ExecutionId = executionId;
            StartFrame = startFrame;
        }
    }

    private struct ResolvedAction
    {
        public CharacterAnimSet.SkillAnimationBinding Binding;
        public CharacterAnimSet.MotionRecipe Motion;
        public int Variant, Layer;
        public float Phase, EntryBlend;
        public bool Changed, TransferUpper;
        public bool Active => Layer >= 0;
        public bool FullBody => Layer == 0;
    }

    private struct FadeWeight
    {
        public float Value, Target;
        private float from, elapsed, duration;

        public void Set(float target, float seconds, bool snap, bool restart = false)
        {
            if (snap || seconds <= 0f)
            {
                Value = Target = from = target;
                elapsed = duration = 0f;
            }
            else if (Target != target || restart)
            {
                from = Value;
                Target = target;
                elapsed = 0f;
                duration = seconds;
            }
        }

        public void Advance(float deltaTime)
        {
            if (duration <= 0f) return;
            elapsed += Mathf.Max(0f, deltaTime);
            Value = Mathf.Lerp(from, Target, elapsed / duration);
            if (elapsed >= duration) duration = 0f;
        }
    }

    private sealed class WeaponLayerState
    {
        public int Index, MotionLayer, Port;
        public string Name;
        public float Hold, Skill;
        public WeaponKind[] Kinds;
        public AvatarMask Mask;
        public bool Additive, AppliesToKind = true;
        public FadeWeight Weight, HoldContribution;
    }

    private readonly Animator animator;
    private readonly CharacterAnimSet settings;
    private readonly RuntimeAnimatorController originalController;
    private readonly AnimatorOverrideController controller;
    private readonly Transform leftToe, rightToe;
    private readonly Dictionary<string, CharacterAnimSet.SkillAnimationBinding> skills = new Dictionary<string, CharacterAnimSet.SkillAnimationBinding>(StringComparer.Ordinal);
    private readonly Dictionary<int, ConfiguredActionTrack> tracks = new Dictionary<int, ConfiguredActionTrack>();
    private readonly WeaponLayerState[] weaponLayers;
    private readonly int idleId, movingId, risingId, fallingId;
    private PlayableGraph graph;
    private AnimatorControllerPlayable locomotion;
    private AnimationLayerMixerPlayable layers;
    private FadeWeight bodyWeight, throwMoveWeight;
    private float throwMoveAngle;
    private bool wasGrounded = true, resumeMoving, wasFullBody, disposed;
    private float previousVerticalSpeed, skillMoveAmount, skillMoveAngle;
    private string activeKey, missingSkillKey;
    private long activeExecutionId, activeStartFrame;
    private int activeVariant = -1, activeLayer = -1, exitCoverLayer = -1;
    private bool finishingExitCover;
    private CharacterAnimSet.SkillAnimationBinding lastSkill;

    internal AnimatorControllerPlayable LocomotionController => locomotion;
    internal bool IsFullBodyPlaying => bodyWeight.Value > 0f;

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
            name = settings.name + " (Instance)", hideFlags = HideFlags.DontSave
        };
        try
        {
            controller.ApplyOverrides(overrides);
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            graph = PlayableGraph.Create(settings.name + " Animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            locomotion = AnimatorControllerPlayable.Create(graph, controller);
            if (settings.ThrowAimEnabled)
            {
                bool blend = false, angle = false;
                for (int i = 0; i < locomotion.GetParameterCount(); i++)
                {
                    var parameter = locomotion.GetParameter(i);
                    if (parameter.type != AnimatorControllerParameterType.Float) continue;
                    blend |= parameter.nameHash == ThrowMoveBlendId;
                    angle |= parameter.nameHash == ThrowMoveAngleId;
                }
                if (!blend || !angle)
                    throw new InvalidOperationException("投掷瞄准需要先通过材料动作生成入口接入方向移动参数。");
            }
            idleId = Animator.StringToHash(settings.IdleState);
            movingId = Animator.StringToHash(settings.MovingState);
            risingId = Animator.StringToHash(settings.RisingState);
            fallingId = Animator.StringToHash(settings.FallingState);
            if (!locomotion.HasState(0, idleId) || !locomotion.HasState(0, movingId)
                || !locomotion.HasState(0, risingId) || !locomotion.HasState(0, fallingId))
                throw new InvalidOperationException("动画配置的地面或空中恢复状态不属于控制器基础层。");
            var configured = settings.WeaponLayerWeights ?? Array.Empty<CharacterAnimSet.WeaponLayerWeight>();
            weaponLayers = new WeaponLayerState[configured.Length];
            for (int i = 0; i < configured.Length; i++)
            {
                var binding = configured[i];
                int index = locomotion.GetLayerIndex(binding.Layer);
                if (index <= 0 || binding.MotionLayer <= 0 || binding.MotionLayer >= locomotion.GetLayerCount())
                    throw new InvalidOperationException("武器动画层或动作来源层无效：" + binding.Layer);
                weaponLayers[i] = new WeaponLayerState
                {
                    Index = index, MotionLayer = binding.MotionLayer, Name = binding.Layer,
                    Hold = binding.HoldWeight, Skill = binding.SkillWeight, Kinds = binding.Kinds,
                    Mask = binding.Mask, Additive = binding.Additive
                };
            }
            Array.Sort(weaponLayers, (a, b) => a.Index.CompareTo(b.Index));
            layers = AnimationLayerMixerPlayable.Create(graph, weaponLayers.Length + 2);
            graph.Connect(locomotion, 0, layers, 0);
            layers.SetInputWeight(0, 1f);
            var body = GetTrack(0);
            graph.Connect(body.Output, body.ReserveOutput(), layers, 1);
            for (int i = 0; i < weaponLayers.Length; i++)
            {
                var layer = weaponLayers[i];
                layer.Port = i + 2;
                var track = GetTrack(layer.MotionLayer);
                graph.Connect(track.Output, track.ReserveOutput(), layers, layer.Port);
                layers.SetLayerMaskFromAvatarMask((uint)layer.Port, layer.Mask);
                layers.SetLayerAdditive((uint)layer.Port, layer.Additive);
            }
            foreach (var binding in settings.SkillAnimations)
            {
                if (binding.Layer != 0 && !tracks.ContainsKey(binding.Layer)
                    || binding.MovingMotion.HasMotion && binding.MovingLayer != 0 && !tracks.ContainsKey(binding.MovingLayer)
                    || binding.ExitUpperBody && !tracks.ContainsKey(binding.ExitUpperLayer))
                    throw new InvalidOperationException("技能动作引用了未配置的蒙版层：" + binding.Key);
                skills.Add(binding.Key, binding);
            }
            var output = AnimationPlayableOutput.Create(graph, "Character", animator);
            output.SetSourcePlayable(layers);
            graph.Play();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private ConfiguredActionTrack GetTrack(int layer)
    {
        if (!tracks.TryGetValue(layer, out var track))
        {
            track = new ConfiguredActionTrack(graph, settings);
            tracks.Add(layer, track);
        }
        return track;
    }

    public bool IsBoundTo(Animator target, CharacterAnimSet configuration) => !disposed
        && animator == target && settings == configuration && graph.IsValid()
        && controller.runtimeAnimatorController == configuration.BaseController
        && animator.runtimeAnimatorController == null;

    public void RefreshClips()
    {
        controller.ApplyOverrides(settings.CreateOverrides());
        ResetActions();
    }

    public void ApplyPose(PlayerAnimState.Frame frame, (bool Drawn, float MoveAmount, WeaponKind Kind) weapon,
        in ActionPose action, float deltaTime, bool throwing, bool snap)
    {
        ApplyLocomotion(frame, deltaTime, throwing);
        float weaponMoveAmount = Mathf.Clamp01(weapon.MoveAmount);
        ApplyWeapon(weapon.Drawn, weaponMoveAmount, weapon.Kind);
        ApplyAction(action, weapon.Drawn, weaponMoveAmount, deltaTime, snap);
    }

    private void ApplyLocomotion(PlayerAnimState.Frame frame, float deltaTime, bool throwing)
    {
        resumeMoving = frame.IsMoving || frame.HasMoveInput;
        Vector3 localMove = Quaternion.Inverse(frame.FacingRotation) * frame.MoveDirection;
        skillMoveAmount = Mathf.Clamp01(new Vector2(localMove.x, localMove.z).magnitude);
        skillMoveAngle = -Mathf.Atan2(localMove.x, localMove.z) * Mathf.Rad2Deg;
        if (settings.ThrowAimEnabled)
        {
            // 同一Walk状态保留步态相位；投掷仅切换基础混合树中的方向片段。
            Vector3 velocity = Quaternion.Inverse(frame.FacingRotation) * frame.PlanarVelocity;
            if (velocity.sqrMagnitude > .000001f)
                throwMoveAngle = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            throwMoveWeight.Set(throwing ? 1f : 0f, settings.ThrowMoveBlendTime, deltaTime <= 0f);
            throwMoveWeight.Advance(deltaTime);
            locomotion.SetFloat(ThrowMoveBlendId, throwMoveWeight.Value);
            locomotion.SetFloat(ThrowMoveAngleId, throwMoveAngle);
        }
        locomotion.SetBool(MovingId, frame.IsMoving);
        locomotion.SetFloat(SpeedId, frame.Speed);
        locomotion.SetFloat(PlaybackId, frame.PlaybackRate);
        locomotion.SetBool(GroundedId, frame.IsGrounded);
        locomotion.SetFloat(VerticalSpeedId, frame.VerticalSpeed);
        bool jumpStarted = !frame.IsGrounded && frame.VerticalSpeed > 0f && (wasGrounded || previousVerticalSpeed <= 0f);
        if (jumpStarted)
        {
            locomotion.SetFloat(TakeoffSpeedId, frame.Speed);
            locomotion.SetFloat(TakeoffFootId, SelectFoot());
            locomotion.SetTrigger(JumpId);
        }
        if (frame.IsGrounded)
        {
            locomotion.ResetTrigger(JumpId);
            if (!wasGrounded)
            {
                locomotion.SetBool(LandToMoveId, frame.HasMoveInput);
                locomotion.SetFloat(LandSpeedId, frame.Speed);
                locomotion.SetFloat(LandFootId, SelectFoot());
            }
        }
        wasGrounded = frame.IsGrounded;
        previousVerticalSpeed = frame.VerticalSpeed;
        if (deltaTime > 0f && settings.TurnDampingTime > 0f)
        {
            float weight = 1f - Mathf.Exp(-deltaTime / settings.TurnDampingTime);
            locomotion.SetFloat(TurnId, Mathf.Lerp(locomotion.GetFloat(TurnId), frame.Turn, weight));
        }
        else locomotion.SetFloat(TurnId, frame.Turn);
    }

    private void ApplyWeapon(bool drawn, float moveAmount, WeaponKind kind)
    {
        if (weaponLayers.Length == 0) return;
        locomotion.SetBool(WeaponDrawnId, drawn);
        locomotion.SetFloat(WeaponMoveAmountId, moveAmount);
        locomotion.SetFloat(WeaponKindId, (float)kind);
        foreach (var layer in weaponLayers)
            layer.AppliesToKind = layer.Kinds == null || layer.Kinds.Length == 0 || Array.IndexOf(layer.Kinds, kind) >= 0;
    }

    private void ApplyAction(in ActionPose pose, bool weaponDrawn, float weaponMoveAmount, float deltaTime, bool snap)
    {
        var action = ResolveAction(pose, snap);
        if (snap) ResetActions();
        if (!action.FullBody && (wasFullBody || snap)) ResumeLocomotion(snap);
        wasFullBody = action.FullBody;
        locomotion.SetBool(SkillActiveId, action.FullBody);

        UpdateActionTracks(action, weaponDrawn, weaponMoveAmount, deltaTime, snap);
        UpdateLayerWeights(action, weaponDrawn, deltaTime, snap);

        activeKey = action.Active ? pose.Key : null;
        activeExecutionId = action.Active ? pose.ExecutionId : 0;
        activeStartFrame = action.Active ? pose.StartFrame : 0;
        activeLayer = action.Layer;
        activeVariant = action.Active ? action.Variant : -1;
        if (action.Active)
        {
            lastSkill = action.Binding;
            missingSkillKey = null;
        }
        else if (!string.IsNullOrEmpty(pose.Key) && missingSkillKey != pose.Key)
        {
            missingSkillKey = pose.Key;
            Debug.LogWarning($"动画配置 {settings.name} 未绑定技能动画：{pose.Key}。", animator);
        }
    }

    private ResolvedAction ResolveAction(in ActionPose pose, bool snap)
    {
        if (string.IsNullOrEmpty(pose.Key) || !skills.TryGetValue(pose.Key, out var binding))
            return new ResolvedAction { Layer = -1 };

        var action = new ResolvedAction { Binding = binding, Layer = binding.Layer, EntryBlend = binding.EntryBlendTime };
        bool moving = binding.MovingInputThreshold > 0f
            ? pose.HadMoveInput && skillMoveAmount > binding.MovingInputThreshold : resumeMoving;
        float cycles = 0f;
        if (moving && binding.MovingMotion.HasMotion)
        {
            action.Variant = 1;
            action.Motion = binding.MovingMotion;
            action.Layer = binding.MovingLayer;
            cycles = binding.MovingLoopCycles;
            if (binding.MovingEntryBlendTime > 0f) action.EntryBlend = binding.MovingEntryBlendTime;
        }
        else if (!moving && pose.HadMoveInput && binding.AfterMovingMotion.HasMotion)
        {
            action.Variant = 2;
            action.Motion = binding.AfterMovingMotion;
            cycles = binding.AfterMovingLoopCycles;
        }

        bool sameExecution = activeKey == pose.Key && activeExecutionId == pose.ExecutionId && activeStartFrame == pose.StartFrame;
        action.Changed = !sameExecution || activeVariant != action.Variant || activeLayer != action.Layer;
        action.TransferUpper = !snap && action.Layer > 0 && activeLayer == 0 && lastSkill.ExitUpperBody
            && lastSkill.ExitUpperLayer == action.Layer && sameExecution;
        float end = binding.ClipEndNormalized <= 0f ? 1f : binding.ClipEndNormalized;
        action.Phase = Mathf.Clamp01(pose.Phase) * end;
        if (binding.Loop || cycles > 0f)
        {
            float time = pose.LoopPhase >= 0f ? pose.LoopPhase : pose.Phase;
            action.Phase = Mathf.Repeat(time * (cycles > 0f ? cycles : 1f), 1f) * end;
        }
        return action;
    }

    private void UpdateActionTracks(in ResolvedAction action, bool weaponDrawn, float weaponMoveAmount, float deltaTime, bool snap)
    {
        if (action.Active)
        {
            if (exitCoverLayer >= 0 && exitCoverLayer != action.Layer)
            {
                exitCoverLayer = -1;
                finishingExitCover = false;
            }
            var track = tracks[action.Layer];
            float sourceCoverage = action.FullBody ? bodyWeight.Value : 0f;
            if (!action.FullBody)
                foreach (var layer in weaponLayers)
                    if (layer.MotionLayer == action.Layer) sourceCoverage = Mathf.Max(sourceCoverage, layer.Weight.Value);
            if (action.TransferUpper) track.CopyPoseFrom(tracks[0]);
            if (snap || action.Changed)
                track.Play(action.Binding.Clip, action.Motion, action.EntryBlend, snap, action.TransferUpper ? 1f : sourceCoverage);
            track.Sample(action.Phase, skillMoveAmount, skillMoveAngle, weaponMoveAmount);
        }
        else if (activeLayer >= 0 && weaponDrawn && !snap)
        {
            if (activeLayer == 0 && lastSkill.ExitUpperBody)
            {
                exitCoverLayer = lastSkill.ExitUpperLayer;
                tracks[exitCoverLayer].CopyPoseFrom(tracks[0]);
                foreach (var layer in weaponLayers)
                    if (layer.Index == exitCoverLayer) layer.Weight.Set(1f, 0f, true);
            }
            else if (activeLayer > 0 && Array.Exists(weaponLayers,
                l => l.MotionLayer == activeLayer && l.Hold == 0f && SkillWeight(lastSkill, l) >= .999f))
            {
                exitCoverLayer = activeLayer;
                finishingExitCover = tracks[activeLayer].Coverage < .999f;
            }
        }
        foreach (var track in tracks.Values)
        {
            track.UpdateParameters(skillMoveAmount, skillMoveAngle, weaponMoveAmount);
            track.Advance(deltaTime);
        }
    }

    private void UpdateLayerWeights(in ResolvedAction action, bool drawn, float deltaTime, bool snap)
    {
        float exitBlend = resumeMoving ? settings.WeaponMoveBlendTime : settings.WeaponWaitBlendTime;
        // Track 的未归一源权重就是可见覆盖率，新片段只经过这一处进入混合。
        if (action.FullBody) bodyWeight.Set(tracks[0].Coverage, 0f, true);
        else bodyWeight.Set(0f, settings.SkillExitBlendTime, snap);
        bodyWeight.Advance(deltaTime);
        foreach (var layer in weaponLayers)
        {
            bool activeOnLayer = action.Active && action.Layer > 0 && layer.MotionLayer == action.Layer && layer.AppliesToKind;
            if (activeOnLayer) layer.Weight.Set(SkillWeight(action.Binding, layer) * tracks[action.Layer].Coverage, 0f, true);
            else if (finishingExitCover && layer.MotionLayer == exitCoverLayer)
                layer.Weight.Set(SkillWeight(lastSkill, layer) * tracks[exitCoverLayer].Coverage, 0f, true);
            else layer.Weight.Set(0f, action.Active ? action.EntryBlend : exitBlend, snap);
            layer.Weight.Advance(deltaTime);
            layers.SetInputWeight(layer.Port, layer.Weight.Value);
            float hold = !layer.AppliesToKind || action.FullBody ? 0f
                : action.Active && action.Layer > 0 ? (layer.MotionLayer == action.Layer ? 0f : SkillWeight(action.Binding, layer))
                : drawn ? layer.Hold : 0f;
            layer.HoldContribution.Set(hold, action.Active ? action.EntryBlend : exitBlend, snap, action.Changed);
            layer.HoldContribution.Advance(deltaTime);
            // 只让剩余的基础姿态承载 Hold；动作和同步蒙版层不会再叠加同一份持武器姿态。
            float remaining = (1f - bodyWeight.Value) * (1f - layer.Weight.Value);
            locomotion.SetLayerWeight(layer.Index, remaining > 0f
                ? Mathf.Clamp01(layer.HoldContribution.Value / remaining) : 0f);
        }
        layers.SetInputWeight(1, bodyWeight.Value);
        foreach (var pair in tracks)
        {
            bool visible = pair.Key == 0 ? bodyWeight.Value > 0f
                : Array.Exists(weaponLayers, l => l.MotionLayer == pair.Key && l.Weight.Value > 0f);
            if (!visible && (!action.Active || action.Layer != pair.Key)) pair.Value.Clear();
        }
        if (finishingExitCover && tracks[exitCoverLayer].Coverage >= .999f) finishingExitCover = false;
        if (!action.Active && !finishingExitCover && !Array.Exists(weaponLayers, l => l.MotionLayer == exitCoverLayer && l.Weight.Value > 0f))
            exitCoverLayer = -1;
    }

    private static float SkillWeight(CharacterAnimSet.SkillAnimationBinding binding, WeaponLayerState layer)
    {
        foreach (var weight in binding.LayerWeights ?? Array.Empty<CharacterAnimSet.SkillLayerWeight>())
            if (weight.Layer == layer.Name) return weight.Weight;
        return layer.Skill;
    }

    private void ResetActions()
    {
        foreach (var track in tracks.Values) track.Clear();
        bodyWeight.Set(0f, 0f, true);
        foreach (var layer in weaponLayers)
        {
            layer.Weight.Set(0f, 0f, true);
            layer.HoldContribution.Set(0f, 0f, true);
        }
        activeKey = null;
        activeExecutionId = activeStartFrame = 0;
        activeLayer = activeVariant = -1;
        exitCoverLayer = -1;
        finishingExitCover = false;
    }

    private void ResumeLocomotion(bool snap)
    {
        int destination = wasGrounded ? (resumeMoving ? movingId : idleId)
            : previousVerticalSpeed > 0f ? risingId : fallingId;
        locomotion.ResetTrigger(JumpId);
        var current = locomotion.GetCurrentAnimatorStateInfo(0);
        bool transitioning = locomotion.IsInTransition(0);
        if (current.fullPathHash == destination)
        {
            if (transitioning) locomotion.Play(destination, 0, current.normalizedTime);
            return;
        }
        if (transitioning)
        {
            var next = locomotion.GetNextAnimatorStateInfo(0);
            if (next.fullPathHash == destination)
            {
                if (snap) locomotion.Play(destination, 0, next.normalizedTime);
                return;
            }
        }
        if (snap || settings.SkillExitBlendTime <= 0f) locomotion.Play(destination, 0, 0f);
        else locomotion.CrossFadeInFixedTime(destination, settings.SkillExitBlendTime, 0);
    }

    /// <summary>所属 View 在提交移动、装备和动作后调用一次；不推进共享技能。</summary>
    public void Evaluate(float deltaTime) => graph.Evaluate(Mathf.Max(0f, deltaTime));

    private float SelectFoot()
    {
        Transform model = animator.transform;
        return model.InverseTransformPoint(leftToe.position).z >= model.InverseTransformPoint(rightToe.position).z ? 0f : 1f;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (graph.IsValid()) graph.Destroy();
        if (animator != null && animator.runtimeAnimatorController == null) animator.runtimeAnimatorController = originalController;
        if (controller != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(controller);
            else UnityEngine.Object.DestroyImmediate(controller);
        }
    }
}
