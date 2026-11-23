using System;
using System.Linq;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Skills;

[Serializable]
public struct MovementStepBinding
{
    [Tooltip("Animator 基础层状态的完整路径。")]
    public string State;
    [Range(0f, 1f), Tooltip("一个动画循环内的触发相位，范围为 [0, 1)。")]
    public float Phase;
    [Min(0f), Tooltip("包含此水平速度，单位为米/秒。")]
    public float MinSpeed;
    [Min(0f), Tooltip("不包含此水平速度，单位为米/秒；零表示不限制上限。")]
    public float MaxSpeed;
    public string AudioKey;
    public string VfxKey;
}

[Serializable]
public struct MovementTakeoffCue
{
    [Min(0f)] public float MinSpeed;
    [Min(0f), Tooltip("不包含此水平速度，单位为米/秒；零表示不限制上限。")]
    public float MaxSpeed;
    public string AudioKey;
}

/// <summary>按显示中的移动状态和动画相位播放本地步伐、起跳与落地提示。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ActorCueView))]
[RequireComponent(typeof(PlayerAnimView))]
[DefaultExecutionOrder(210)]
public sealed class MovementCueView : ActorView, IResettableActorView, IDisposable
{
    [SerializeField] private Animator animator;
    [SerializeField] private MovementStepBinding[] steps = Array.Empty<MovementStepBinding>();
    [SerializeField] private string jumpAudioKey = "";
    [SerializeField] private string landAudioKey = "";
    [SerializeField] private MovementTakeoffCue[] takeoffCues = Array.Empty<MovementTakeoffCue>();

    private ActorCueView cues;
    private PlayerAnimView animationView;
    private PlayerMoveComp movement;
    private int[] stateHashes = Array.Empty<int>();
    private bool ready, hasGrounded, wasGrounded, hasAnimation;
    private int previousState;
    private float previousTime;

    public void Configure(Animator animator, MovementStepBinding[] steps, string jumpAudioKey, string landAudioKey)
    {
        this.animator = animator;
        this.steps = steps ?? Array.Empty<MovementStepBinding>();
        this.jumpAudioKey = jumpAudioKey;
        this.landAudioKey = landAudioKey;
        ResetPresentation();
        if (ready) ValidateConfiguration();
    }

    public void ConfigureTakeoffCues(MovementTakeoffCue[] bindings)
    {
        takeoffCues = bindings ?? Array.Empty<MovementTakeoffCue>();
        ResetPresentation();
        if (ready) ValidateConfiguration();
    }

    public override void Init(ActorBase actor)
    {
        ready = false;
        cues = GetComponent<ActorCueView>();
        animationView = GetComponent<PlayerAnimView>();
        movement = actor.Components.Get<PlayerMoveComp>();
        ValidateConfiguration();
        ResetPresentation();
        base.Init(actor);
        ready = true;
    }

    private void ValidateConfiguration()
    {
        if (animator == null || animationView == null || cues.Library == null || movement == null)
            throw new InvalidOperationException("移动提示需要 Animator、表现资源库和 PlayerMoveComp。");
        stateHashes = new int[steps.Length];
        for (int i = 0; i < steps.Length; i++)
        {
            MovementStepBinding step = steps[i];
            if (string.IsNullOrWhiteSpace(step.State) || !animationView.HasLocomotionState(Animator.StringToHash(step.State)))
                throw new InvalidOperationException("移动提示的基础层状态不存在：" + step.State);
            if (float.IsNaN(step.Phase) || step.Phase < 0f || step.Phase >= 1f)
                throw new InvalidOperationException("移动步伐相位必须在 [0, 1) 内。");
            if (!float.IsFinite(step.MinSpeed) || !float.IsFinite(step.MaxSpeed) || step.MinSpeed < 0f
                || (step.MaxSpeed != 0f && step.MaxSpeed <= step.MinSpeed))
                throw new InvalidOperationException("移动步伐速度下限须非负，上限须大于下限；零表示无上限。");
            stateHashes[i] = Animator.StringToHash(step.State);
            ValidateCue(step.AudioKey, SkillCueKind.Audio);
            ValidateCue(step.VfxKey, SkillCueKind.Vfx);
        }
        ValidateCue(jumpAudioKey, SkillCueKind.Audio);
        ValidateCue(landAudioKey, SkillCueKind.Audio);
        foreach (MovementTakeoffCue cue in takeoffCues)
        {
            if (!float.IsFinite(cue.MinSpeed) || !float.IsFinite(cue.MaxSpeed) || cue.MinSpeed < 0f
                || (cue.MaxSpeed != 0f && cue.MaxSpeed <= cue.MinSpeed))
                throw new InvalidOperationException("起跳提示速度下限须非负，上限须大于下限；零表示无上限。");
            ValidateCue(cue.AudioKey, SkillCueKind.Audio);
        }
    }

    private void ValidateCue(string key, SkillCueKind kind)
    {
        if (string.IsNullOrEmpty(key)) return;
        CueBinding binding = cues.Library.Find(key);
        bool valid = binding != null && (kind == SkillCueKind.Vfx ? binding.Prefab != null
            : binding.AudioClips != null && binding.AudioClips.Any(clip => clip != null));
        if (!valid) throw new InvalidOperationException("移动提示的资源未绑定：" + key);
    }

    private void LateUpdate()
    {
        if (!ready) return;
        if (Timeline == null && Actor.Id != Actor.World.LocalActorId) { ResetPresentation(); return; }
        if (!animator.isActiveAndEnabled) { ResetPresentation(); return; }
        var velocity = Timeline != null ? Timeline.Current.Velocity
            : new Vector3(movement.Velocity.X.ToFloat(), movement.Velocity.Y.ToFloat(), movement.Velocity.Z.ToFloat());
        bool grounded = Timeline != null ? Timeline.Current.Data.IsGrounded : movement.IsGrounded;
        bool launched = Timeline != null ? Timeline.Current.Data.IsLaunched : movement.IsLaunched;
        var locomotion = animationView.AnimationPlayer.LocomotionController;
        AnimatorStateInfo state = locomotion.GetCurrentAnimatorStateInfo(0);
        float previous = previousTime;
        bool sameState = hasAnimation && previousState == state.fullPathHash;
        bool rewound = sameState && state.normalizedTime < previous;
        float speed = Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z);
        if (rewound) hasGrounded = false;
        if (hasGrounded)
        {
            if (wasGrounded && !grounded && !launched && velocity.y > 0f)
            {
                Play(jumpAudioKey, SkillCueKind.Audio);
                foreach (MovementTakeoffCue cue in takeoffCues)
                    if (speed >= cue.MinSpeed && (cue.MaxSpeed == 0f || speed < cue.MaxSpeed))
                        Play(cue.AudioKey, SkillCueKind.Audio);
            }
            else if (!wasGrounded && grounded) Play(landAudioKey, SkillCueKind.Audio);
        }
        hasGrounded = true;
        wasGrounded = grounded;

        previousState = state.fullPathHash;
        previousTime = state.normalizedTime;
        hasAnimation = true;
        // 跳帧超过一个循环时只建立新基线，避免恢复显示后补播历史脚步。
        if (!sameState || rewound || previousTime - previous > 1f
            || !grounded || speed <= .01f || animationView.AnimationPlayer.IsFullBodyPlaying) return;
        if (locomotion.IsInTransition(0) && locomotion.GetNextAnimatorStateInfo(0).fullPathHash != state.fullPathHash) return;
        for (int i = 0; i < steps.Length; i++)
        {
            if (stateHashes[i] != state.fullPathHash) continue;
            MovementStepBinding step = steps[i];
            if (speed < step.MinSpeed || (step.MaxSpeed != 0f && speed >= step.MaxSpeed)) continue;
            float crossing = Mathf.Floor(previous - step.Phase) + 1f + step.Phase;
            if (crossing > previousTime) continue;
            Play(step.AudioKey, SkillCueKind.Audio);
            Play(step.VfxKey, SkillCueKind.Vfx);
        }
    }

    private void Play(string key, SkillCueKind kind)
    {
        cues.PlayLocal(key, kind);
    }

    public void ResetPresentation()
    {
        hasGrounded = false;
        hasAnimation = false;
    }

    private void OnDisable() => ResetPresentation();

    public void Dispose()
    {
        ready = false;
        ResetPresentation();
    }

    private void OnDestroy() => Dispose();
}
