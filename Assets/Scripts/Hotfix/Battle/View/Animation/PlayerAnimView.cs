using System;
using UnityEngine;
using UnityEngine.Serialization;
using Zelda.Core;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Skills;

/// <summary>通过 ActorView 绑定 Actor，将逻辑状态交给独立动画状态与 Animator 播放器。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class PlayerAnimView : ActorView, IResettableActorView, IDisposable
{
    private const string EatMeatAnimation = "item_eat_meat";
    private const string EatStaminaAnimation = "item_eat_stamina";
    private const string ThrowAnimation = "item_throw";
    private const string ThrowPrepareAnimation = "item_throw_charge";
    private const string ThrowHoldAnimation = "item_throw_wait";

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

    [SerializeField, InspectorName("手部挂点")]
    private Transform handSocket;

    [SerializeField, InspectorName("收纳骨骼")]
    private Transform storedParent;

    private MountedWeapon mountedWeapon;
    private HeldThrowable heldThrowable;
    private Transform throwAimBone;
    private Vector3 throwAimPivot;
    private float throwAimPitch;
    private Vector3 unposedThrowAimPosition;
    private Quaternion unposedThrowAimRotation;

    internal Transform Weapon => mountedWeapon?.Weapon;
    internal string SkillAnimationKey { get; private set; }
    internal float SkillAnimationPhase { get; private set; }

    // 逻辑组件引用
    private PlayerComp _player;
    private PlayerMoveComp _movement;
    private InputStateComp _input;
    private TransformComp _logicTransform;
    private SkillComp _skill;
    private CombatStateComp _combatState;
    private WeaponComp _weaponState;
    private InventoryComp _inventory;

    /// <summary>本地从此时间线播放确认受击与道具动作；移动、朝向和普通技能仍读预测头。</summary>
    public ActorViewTimeline ConfirmedReactions { get; internal set; }

    // 角色独立的播放状态
    private PlayerAnimState _state;
    private AnimatorPlayer _animationPlayer;

    internal AnimatorPlayer AnimationPlayer => _animationPlayer;

    // 其他 View 可先初始化；播放器接管前使用预制体原有 Controller 校验移动配置。
    internal bool HasLocomotionState(int stateHash) => _animationPlayer == null
        ? animator.HasState(0, stateHash) : _animationPlayer.LocomotionController.HasState(0, stateHash);

    public override void Init(ActorBase actor)
    {
        RestoreThrowAimPose();
        _player = actor.Components.Get<PlayerComp>();
        _movement = actor.Components.Get<PlayerMoveComp>();
        _input = actor.Components.Get<InputStateComp>();
        _logicTransform = actor.Components.Get<TransformComp>();
        _skill = actor.Components.Get<SkillComp>();
        _combatState = actor.Components.Get<CombatStateComp>();
        _weaponState = actor.Components.Get<WeaponComp>();
        _inventory = actor.Components.Get<InventoryComp>();
        throwAimBone = animationSet.ThrowAimEnabled
            ? Array.Find(visualRoot.GetComponentsInChildren<Transform>(true), bone => bone.name == animationSet.ThrowAimBone) : null;
        if (animationSet.ThrowAimEnabled && throwAimBone == null)
            throw new InvalidOperationException("投掷上身骨骼不存在：" + animationSet.ThrowAimBone);
        if (animationSet.ThrowAimEnabled)
        {
            var config = _inventory.ThrowConfig;
            throwAimPivot = new Vector3(Zelda.Simulation.Math.Fix64.FromRaw(config.ReleasePivotXRaw).ToFloat(),
                Zelda.Simulation.Math.Fix64.FromRaw(config.ReleasePivotYRaw).ToFloat(),
                Zelda.Simulation.Math.Fix64.FromRaw(config.ReleasePivotZRaw).ToFloat());
        }
        throwAimPitch = 0f;
        if (handSocket == null || storedParent == null || _weaponState == null)
            throw new InvalidOperationException("武器表现需要手部、收纳骨骼挂点和 WeaponComp。");
        var prefabs = ((ClientRoot)actor.Root).Prefabs;
        mountedWeapon?.Dispose();
        mountedWeapon = new MountedWeapon(prefabs, handSocket, storedParent);
        heldThrowable?.Dispose();
        heldThrowable = new HeldThrowable(prefabs, actor.World.Items, handSocket);

        // 覆盖控制器属于当前角色；重复绑定同一配置时复用，不修改共享资源。
        if (_animationPlayer == null || !_animationPlayer.IsBoundTo(animator, animationSet))
        {
            _animationPlayer?.Dispose();
            _animationPlayer = new AnimatorPlayer(animator, animationSet, leftToe, rightToe);
        }
        else _animationPlayer.RefreshClips();
        _state = new PlayerAnimState(animationSet);
        base.Init(actor);
        // 快照已经恢复逻辑状态；立即定位朝向、移动参数与动作采样时间。
        UpdatePresentation(0f, true);
    }

    private void Update()
    {
        // 根先推进逻辑，随后统一求值播放图，LateUpdate 声画与布料读取最终骨骼。
        if (_state == null || !animator.isActiveAndEnabled) return;
        UpdatePresentation(Time.deltaTime, false);
    }

    private readonly struct Presentation
    {
        public readonly ActorViewTimeline.State Motion;
        public readonly ItemThrowState Throw;
        public readonly double ThrowFrame;
        public readonly float WeaponMoveAmount;
        public readonly AnimatorPlayer.ActionPose Action;

        public Presentation(ActorViewTimeline.State motion, ItemThrowState throwing, double throwFrame,
            float weaponMoveAmount, AnimatorPlayer.ActionPose action)
        {
            Motion = motion;
            Throw = throwing;
            ThrowFrame = throwFrame;
            WeaponMoveAmount = weaponMoveAmount;
            Action = action;
        }
    }

    private void UpdatePresentation(float deltaTime, bool snapFacing)
    {
        var presentation = ReadPresentation();
        var motion = presentation.Motion;
        var data = motion.Data;
        var throwing = presentation.Throw;
        double throwFrame = presentation.ThrowFrame;
        bool aiming = throwing.Phase != ItemThrowPhase.None && throwFrame >= throwing.StartFrame;
        var planarVelocity = new Vector3(motion.Velocity.x, 0f, motion.Velocity.z);
        var frame = _state.Evaluate(planarVelocity, data.MoveDirection, motion.Rotation,
            _player.WalkSpeed.ToFloat(), _player.RunSpeed.ToFloat(), visualRoot.rotation, deltaTime,
            snapFacing || aiming, data.IsGrounded, motion.Velocity.y);
        if (snapFacing || aiming || deltaTime > 0f) visualRoot.rotation = frame.FacingRotation;

        mountedWeapon.Update(data.WeaponKey, data.WeaponPrefabKey, data.WeaponDrawn);
        heldThrowable.Update(throwing, throwFrame, snapFacing);
        SkillAnimationKey = presentation.Action.Key;
        SkillAnimationPhase = presentation.Action.Phase;
        var weapon = (data.WeaponDrawn, presentation.WeaponMoveAmount, data.WeaponKind);
        _animationPlayer.ApplyPose(frame, weapon, presentation.Action, deltaTime, aiming, snapFacing);
        RestoreThrowAimPose();
        _animationPlayer.Evaluate(deltaTime);
        ApplyThrowAimPose(throwing, throwFrame, aiming, deltaTime, snapFacing);
    }

    private Presentation ReadPresentation()
    {
        var remote = Timeline;
        if (remote != null)
        {
            var state = remote.Current;
            var data = state.Data;
            var throwing = data.Health > 0f && data.LastDamageFrame <= data.ItemThrow.DamageFrame ? data.ItemThrow : default;
            double frame = remote.PlaybackFrame;
            var action = ResolveAction(remote.ReadSkill(Actor, state), state.SkillTickFraction, throwing, frame, remote);
            return new Presentation(state, throwing, frame, WeaponMoveAmount(data), action);
        }

        // 未分配控制关系时仅显示移动。武器和普通技能需要本人预测或远端确认。
        var velocity = _movement.Velocity;
        var rotation = _logicTransform.Rotation;
        var localData = new ActorViewTimeline.DiscreteState
        {
            MoveDirection = new Vector3(_input.Input.MoveX.ToFloat(), 0f, _input.Input.MoveZ.ToFloat()),
            IsGrounded = _movement.IsGrounded
        };
        bool local = Actor.Id == Actor.World.LocalActorId;
        if (local)
        {
            localData.WeaponDrawn = _weaponState.IsDrawn;
            localData.WeaponKey = _weaponState.EquippedItem?.Config.Key;
            localData.WeaponPrefabKey = _weaponState.Equipped?.PrefabKey;
            localData.WeaponKind = _weaponState.Equipped?.Kind ?? default;
            localData.RunPressed = _input.Input.RunPressed;
            localData.IsStaminaExhausted = _combatState?.IsStaminaExhausted == true;
        }
        var motion = new ActorViewTimeline.State(Vector3.zero,
            new Quaternion(rotation.X.ToFloat(), rotation.Y.ToFloat(), rotation.Z.ToFloat(), rotation.W.ToFloat()),
            new Vector3(velocity.X.ToFloat(), velocity.Y.ToFloat(), velocity.Z.ToFloat()), localData);
        long predictedFrame = Actor.World.Frame;
        if (!local) return new Presentation(motion, default, predictedFrame, 0f, default);

        ItemThrowState localThrow = _inventory != null && _combatState?.IsDead != true
            && (_combatState == null || _combatState.LastDamageFrame <= _inventory.Throw.DamageFrame)
            ? _inventory.Throw : default;
        Skill skill = _skill?.CurrentSkill;
        float fraction = 0f;
        var confirmed = ConfirmedReactions;
        if (confirmed != null)
        {
            var reaction = _combatState == null ? default : new ActorViewTimeline.Reaction(_combatState.ReactionFrame,
                _combatState.SourceActorId, _combatState.ModuleIndex, _combatState.EndFrame);
            var sample = confirmed.SelectLocalReaction(reaction);
            if (sample.HasValue)
            {
                skill = confirmed.ReadSkill(Actor, sample.Value);
                fraction = sample.Value.SkillTickFraction;
            }
        }
        var localAction = ResolveAction(skill, fraction, localThrow, predictedFrame, confirmed);
        return new Presentation(motion, localThrow, predictedFrame, WeaponMoveAmount(localData), localAction);
    }

    private static float WeaponMoveAmount(ActorViewTimeline.DiscreteState data)
    {
        // 保留模拟摇杆幅度；跑步输入映射到全幅，走路映射到低输入侧。
        bool run = data.RunPressed && !data.IsStaminaExhausted;
        return Mathf.Clamp01(data.MoveDirection.magnitude) * (run ? 1f : 0.5f);
    }

    private void ApplyThrowAimPose(ItemThrowState throwing, double frame, bool aiming, float deltaTime, bool snap)
    {
        if (throwAimBone == null) return;
        float target = 0f;
        if (aiming)
        {
            var direction = throwing.AimDirection;
            // 共享方向已按项目配置限角；不读取设备，不用浮点骨骼反推弹道。
            float horizontal = Mathf.Sqrt(direction.X.ToFloat() * direction.X.ToFloat() + direction.Z.ToFloat() * direction.Z.ToFloat());
            target = -Mathf.Atan2(direction.Y.ToFloat(), horizontal) * Mathf.Rad2Deg;
            if (throwing.Released && animationSet.ThrowAimRecoverTime > 0f)
                target *= Mathf.Clamp01((float)((throwing.EndFrame - frame) / (animationSet.ThrowAimRecoverTime * RootProc.FixedTickRate)));
        }
        float recover = animationSet.ThrowAimRecoverTime;
        // 正常收尾随同一逻辑游标回正；取消时以短暂淡出承接下一动作。
        throwAimPitch = aiming || snap || recover <= 0f ? target
            : Mathf.MoveTowards(throwAimPitch, target, 90f / recover * Mathf.Max(0f, deltaTime));
        if (Mathf.Abs(throwAimPitch) > .0001f)
        {
            unposedThrowAimPosition = throwAimBone.localPosition;
            unposedThrowAimRotation = throwAimBone.localRotation;
            throwAimBone.RotateAround(visualRoot.TransformPoint(throwAimPivot), visualRoot.right, throwAimPitch);
        }
    }

    private void RestoreThrowAimPose()
    {
        // 混合图可能沿用没有动画曲线的通道；求值前撤销上一帧的瞄准修正。
        if (throwAimBone != null && Mathf.Abs(throwAimPitch) > .0001f)
            throwAimBone.SetLocalPositionAndRotation(unposedThrowAimPosition, unposedThrowAimRotation);
    }

    private AnimatorPlayer.ActionPose ResolveAction(Skill skill, float fraction, ItemThrowState throwing,
        double throwFrame, ActorViewTimeline confirmed)
    {
        if (skill != null)
        {
            bool hadMoveInput = false;
            foreach (ISkillModule module in skill.Modules)
                if (module is MoveModule move && move.HadInput) { hadMoveInput = true; break; }
            foreach (ISkillModule module in skill.Modules)
                if (module is AnimationModule animation && (animation.IsPlaying
                    || (skill.ElapsedTicks == 0 && animation.Config.StartTick == 0)
                    || (skill.Config.WaitForGrounded && skill.ElapsedTicks == skill.Config.DurationTicks
                        && animation.Config.EndTick == skill.Config.DurationTicks)))
                {
                    int duration = animation.Config.EndTick - animation.Config.StartTick;
                    // 最后一个采样点与受击挂点轨迹都使用 elapsed - 1。
                    float phase = skill.ElapsedTicks == skill.Config.DurationTicks ? (duration - 1f) / duration
                        : animation.IsPlaying ? (animation.ElapsedTicks - 1f + fraction) / duration : 0f;
                    float loopPhase = animation.Config.LoopTicks > 0
                        ? (animation.Config.LoopOffsetTicks + Mathf.Max(0f, animation.ElapsedTicks - 1f + fraction))
                            / animation.Config.LoopTicks : -1f;
                    return new AnimatorPlayer.ActionPose(animation.Config.AnimationKey, phase, loopPhase, hadMoveInput,
                        skill.ExecutionId, skill.StartFrame);
                }
        }

        var throwAction = ResolveThrowAction(throwing, throwFrame);
        return throwAction.Key != null ? throwAction : ResolveSupplyAction(confirmed);
    }

    private AnimatorPlayer.ActionPose ResolveThrowAction(ItemThrowState throwing, double frame)
    {
        string key = throwing.Phase switch
        {
            ItemThrowPhase.Prepare => ThrowPrepareAnimation,
            ItemThrowPhase.Hold => ThrowHoldAnimation,
            ItemThrowPhase.Release => ThrowAnimation,
            _ => null
        };
        if (key == null || frame < throwing.PhaseStartFrame) return default;
        foreach (var binding in animationSet.SkillAnimations)
        {
            if (binding.Key != key) continue;
            AnimationClip clip = animationSet.ResolveClip(binding.Clip);
            // 共享阶段边界按 Tick 量化，动画仍按原片段秒长采样。
            float end = binding.ClipEndNormalized <= 0f ? 1f : binding.ClipEndNormalized;
            float phase = (float)((frame - throwing.PhaseStartFrame) / (clip.length * end * RootProc.FixedTickRate));
            return new AnimatorPlayer.ActionPose(key, phase, startFrame: throwing.StartFrame);
        }
        return default;
    }

    private AnimatorPlayer.ActionPose ResolveSupplyAction(ActorViewTimeline confirmed)
    {
        if (confirmed == null) return default;
        var state = confirmed.Current.Data;
        var use = confirmed.ActiveSupply;
        if (use.ItemId == 0) return default;

        string key = state.SupplyKind == SupplyKind.Health ? EatMeatAnimation : EatStaminaAnimation;
        foreach (var binding in animationSet.SkillAnimations ?? Array.Empty<CharacterAnimSet.SkillAnimationBinding>())
            if (binding.Key == key && binding.Clip != null)
                return new AnimatorPlayer.ActionPose(key, (float)((confirmed.PlaybackFrame - use.StartFrame) / (use.EndFrame - use.StartFrame)),
                    startFrame: use.StartFrame);
        return default;
    }

    internal bool TryGetThrowableReleaseHand(long itemId, long releaseFrame, out Vector3 position)
    {
        if (heldThrowable != null) return heldThrowable.TryGetReleaseHand(itemId, releaseFrame, out position);
        position = default;
        return false;
    }

    public void ResetPresentation() => heldThrowable?.Dispose();

    public void Dispose()
    {
        RestoreThrowAimPose();
        throwAimPitch = 0f;
        SkillAnimationKey = null;
        _state = null;
        _skill = null;
        _combatState = null;
        _weaponState = null;
        _inventory = null;
        heldThrowable?.Dispose();
        heldThrowable = null;
        mountedWeapon?.Dispose();
        mountedWeapon = null;
        ConfirmedReactions = null;
        _animationPlayer?.Dispose();
        _animationPlayer = null;
    }

    private void OnDestroy() => Dispose();
}

internal sealed class MountedWeapon : IDisposable
{
    private readonly PrefabCatalog prefabs;
    private readonly Transform hand, storage;
    private EquippedWeaponView instance;
    private string prefabKey;

    public Transform Weapon => instance != null ? instance.Weapon : null;

    public MountedWeapon(PrefabCatalog prefabs, Transform hand, Transform storage)
    {
        this.prefabs = prefabs;
        this.hand = hand;
        this.storage = storage;
    }

    public void Update(string key, string requestedPrefab, bool drawn)
    {
        if (prefabKey != requestedPrefab)
        {
            Dispose();
            if (!string.IsNullOrEmpty(requestedPrefab))
            {
                var original = prefabs.Get(requestedPrefab).GetComponent<EquippedWeaponView>();
                if (original == null) throw new InvalidOperationException("装备预制体缺少 EquippedWeaponView：" + requestedPrefab);
                instance = UnityEngine.Object.Instantiate(original);
                instance.name = key;
                try { instance.Bind(hand, storage); }
                catch
                {
                    Dispose();
                    throw;
                }
            }
            prefabKey = requestedPrefab;
        }
        if (instance != null) instance.SetDrawn(drawn);
    }

    public void Dispose()
    {
        if (instance != null) instance.Release();
        instance = null;
        prefabKey = null;
    }
}

internal sealed class HeldThrowable : IDisposable
{
    private readonly PrefabCatalog prefabs;
    private readonly ItemLibrary items;
    private readonly Transform hand;
    private GameObject instance;
    private (long ItemId, long StartFrame) held;
    private (long ItemId, long ReleaseFrame) handoff;

    public HeldThrowable(PrefabCatalog prefabs, ItemLibrary items, Transform hand)
    {
        this.prefabs = prefabs;
        this.items = items;
        this.hand = hand;
    }

    public void Update(ItemThrowState throwing, double frame, bool snap)
    {
        handoff = default;
        var execution = (throwing.ItemId, throwing.StartFrame);
        bool holding = throwing.Phase != ItemThrowPhase.None && frame >= throwing.StartFrame
            && !(throwing.Released && frame >= throwing.ReleaseFrame);
        if (!holding)
        {
            bool released = !snap && throwing.Released && instance != null && held == execution;
            Dispose();
            if (released) handoff = (throwing.ItemId, throwing.ReleaseFrame);
            return;
        }
        if (instance != null && held == execution) return;
        Dispose();
        string prefabKey = items.Get(throwing.ItemKey).Throwable?.PrefabKey;
        if (string.IsNullOrEmpty(prefabKey)) return;
        instance = UnityEngine.Object.Instantiate(prefabs.Get(prefabKey), hand, false);
        instance.name = throwing.ItemKey + " (Held)";
        instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        held = execution;
    }

    public bool TryGetReleaseHand(long itemId, long releaseFrame, out Vector3 position)
    {
        if (handoff == (itemId, releaseFrame))
        {
            position = hand.position;
            return true;
        }
        position = default;
        return false;
    }

    public void Dispose()
    {
        if (instance != null)
        {
            instance.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(instance);
            else UnityEngine.Object.DestroyImmediate(instance);
        }
        instance = null;
        held = handoff = default;
    }
}
