using System;
using System.IO;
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

    private PrefabCatalog prefabs;
    private EquippedWeaponView equippedWeapon;
    private string presentedWeaponPrefabKey;
    private GameObject heldThrowable;
    private long heldThrowableId;
    private long heldThrowableStart;
    private (long ItemId, long ReleaseFrame) throwableHandoff;
    private Transform throwAimBone;
    private Vector3 throwAimPivot;
    private float throwAimPitch;
    private Vector3 unposedThrowAimPosition;
    private Quaternion unposedThrowAimRotation;

    internal Transform Weapon => equippedWeapon != null ? equippedWeapon.Weapon : null;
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

    // 独立组件解析时间线中的确认快照，只读取，不推进技能。
    private SkillComp _confirmedSkill;
    private byte[] _confirmedSkillSnapshot;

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
        ResetPresentation();
        if (equippedWeapon != null) equippedWeapon.Release();
        equippedWeapon = null;
        presentedWeaponPrefabKey = null;
        if (handSocket == null || storedParent == null || _weaponState == null)
            throw new InvalidOperationException("武器表现需要手部、收纳骨骼挂点和 WeaponComp。");
        prefabs = ((ClientRoot)actor.Root).Prefabs;
        _confirmedSkill = null;
        _confirmedSkillSnapshot = null;
        if (_skill != null)
        {
            _confirmedSkill = new SkillComp();
            _confirmedSkill.Init(actor);
        }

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
        ItemThrowState throwing = ReadThrowPresentation(out double throwFrame);
        bool aiming = throwing.Phase != ItemThrowPhase.None && throwFrame >= throwing.StartFrame;
        var frame = _state.Evaluate(planarVelocity, simulatedMoveDirection, facingRotation, _player.WalkSpeed.ToFloat(), _player.RunSpeed.ToFloat(),
            visualRoot.rotation, deltaTime, snapFacing || aiming, Timeline != null ? Timeline.Current.IsGrounded : _movement.IsGrounded, velocity.y);
        if (snapFacing || aiming || deltaTime > 0f)
            visualRoot.rotation = frame.FacingRotation;
        ApplyWeaponPresentation();
        throwableHandoff = default;
        ApplyHeldThrowablePresentation(throwing, throwFrame, snapFacing);
        _animationPlayer.Apply(frame, deltaTime, aiming);
        ApplySkillPresentation(throwing, throwFrame, deltaTime, snapFacing);
        RestoreThrowAimPose();
        _animationPlayer.Evaluate(deltaTime);
        ApplyThrowAimPose(throwing, throwFrame, aiming, deltaTime, snapFacing);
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

    private void ApplyWeaponPresentation()
    {
        // 控制关系尚未确定或远端没有确认时间线时，不能读取远端预测头的武器状态。
        bool local = Actor.World.LocalActorId != 0 && Actor.Id == Actor.World.LocalActorId;
        bool drawn = Timeline != null ? Timeline.Current.WeaponDrawn
            : local && _weaponState != null && _weaponState.IsDrawn;
        string key = Timeline != null ? Timeline.Current.WeaponKey ?? "" : local ? _weaponState?.EquippedItem?.Config.Key ?? "" : "";
        string prefabKey = Timeline != null ? Timeline.Current.WeaponPrefabKey ?? ""
            : local ? _weaponState?.Equipped?.PrefabKey ?? "" : "";
        WeaponKind kind = Timeline != null ? Timeline.Current.WeaponKind : local ? _weaponState?.Equipped?.Kind ?? default : default;
        if (presentedWeaponPrefabKey != prefabKey)
        {
            if (equippedWeapon != null) equippedWeapon.Release();
            equippedWeapon = null;
            if (prefabKey.Length != 0)
            {
                var source = prefabs.Get(prefabKey).GetComponent<EquippedWeaponView>();
                if (source == null) throw new InvalidOperationException("装备预制体缺少 EquippedWeaponView：" + prefabKey);
                equippedWeapon = Instantiate(source);
                equippedWeapon.name = key;
                try { equippedWeapon.Bind(handSocket, storedParent); }
                catch
                {
                    equippedWeapon.Release();
                    equippedWeapon = null;
                    throw;
                }
            }
            presentedWeaponPrefabKey = prefabKey;
        }
        if (equippedWeapon != null) equippedWeapon.SetDrawn(drawn);
        var direction = Timeline != null ? Timeline.Current.MoveDirection
            : local ? new Vector3(_input.MoveX.ToFloat(), 0f, _input.MoveZ.ToFloat()) : Vector3.zero;
        // 跑步混合受当前显示状态的耗尽锁限制，远端只读取同帧确认状态。
        bool run = Timeline != null ? Timeline.Current.RunPressed && !Timeline.Current.IsStaminaExhausted
            : local && _input.RunPressed && _combatState?.IsStaminaExhausted != true;
        // 模拟摇杆保留幅度；键盘走路映射到低输入侧，Shift 跑步映射到全幅度。
        float amount = Mathf.Clamp01(direction.magnitude) * (run ? 1f : 0.5f);
        _animationPlayer.ApplyWeapon(drawn, amount, kind);
    }

    private void ApplySkillPresentation(ItemThrowState throwing, double throwFrame, float deltaTime, bool snap)
    {
        SkillComp source = _skill;
        float fraction = 0f;
        byte[] snapshot = null;
        // 远端尚未建立确认时间线时先保持移动表现，不能短暂显示预测头中的攻击。
        if (Timeline == null && (Actor.World.LocalActorId == 0 || Actor.Id != Actor.World.LocalActorId))
            source = null;
        if (Timeline != null)
        {
            snapshot = Timeline.Current.SkillSnapshot;
            source = snapshot == null ? null : _confirmedSkill;
            fraction = Timeline.Current.SkillTickFraction;
        }
        else if (ConfirmedReactions != null)
        {
            var reaction = _combatState == null ? default : new ActorViewTimeline.Reaction(_combatState.ReactionFrame,
                _combatState.SourceActorId, _combatState.ModuleIndex, _combatState.EndFrame);
            var confirmed = ConfirmedReactions.SelectLocalReaction(reaction);
            if (confirmed.HasValue)
            {
                snapshot = confirmed.Value.SkillSnapshot;
                fraction = confirmed.Value.SkillTickFraction;
                source = _confirmedSkill;
            }
        }
        if (snapshot != null && !ReferenceEquals(snapshot, _confirmedSkillSnapshot))
        {
            using (var stream = new MemoryStream(snapshot, false))
            using (var reader = new BinaryReader(stream))
            {
                source.ReadSnapshot(reader);
                if (stream.Position != stream.Length) throw new InvalidDataException("技能表现快照长度不匹配。");
            }
            _confirmedSkillSnapshot = snapshot;
        }

        if (source?.CurrentSkill is Skill skill)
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
                    // 保持最后一个逻辑采样点，与受击挂点轨迹的 elapsed - 1 索引一致。
                    float phase = skill.ElapsedTicks == skill.Config.DurationTicks ? (duration - 1f) / duration
                        : animation.IsPlaying ? (animation.ElapsedTicks - 1f + fraction) / duration : 0f;
                    // 循环进度来自共享模块快照，与命中挂点使用同一个周期。
                    float loopPhase = animation.Config.LoopTicks > 0
                        ? (animation.Config.LoopOffsetTicks + Mathf.Max(0f, animation.ElapsedTicks - 1f + fraction))
                            / animation.Config.LoopTicks : -1f;
                    SkillAnimationKey = animation.Config.AnimationKey;
                    SkillAnimationPhase = phase;
                    _animationPlayer.ApplySkill(animation.Config.AnimationKey, phase, deltaTime, snap, loopPhase, hadMoveInput,
                        skill.ExecutionId, skill.StartFrame);
                    return;
                }
        }
        if (ApplyThrowPresentation(throwing, throwFrame, deltaTime, snap) || ApplyConfirmedItemPresentation(deltaTime, snap)) return;
        SkillAnimationKey = null;
        _animationPlayer.ApplySkill(null, 0f, deltaTime, snap);
    }

    private bool ApplyConfirmedItemPresentation(float deltaTime, bool snap)
    {
        // 与移动、受击共用同一确认播放游标，不能提前显示最新网络帧里的道具动作。
        var timeline = Timeline ?? ConfirmedReactions;
        if (timeline == null) return false;
        var state = timeline.Current;
        if (state.Health <= 0f) return false;
        var use = state.ItemUse;
        double frame = timeline.PlaybackFrame;
        bool usingSupply = use.ItemId != 0 && frame >= use.StartFrame && frame < use.EndFrame
            && state.LastDamageFrame <= use.DamageFrame;
        string key = usingSupply ? state.SupplyKind == SupplyKind.Health ? EatMeatAnimation : EatStaminaAnimation
            : null;
        if (key == null) return false;
        // 补给动作是可选资源；未绑定时沿用移动和技能表现，不产生缺少动画的警告。
        foreach (var binding in animationSet.SkillAnimations ?? Array.Empty<CharacterAnimSet.SkillAnimationBinding>())
        {
            if (binding.Key != key || binding.Clip == null) continue;
            float phase = (float)((frame - use.StartFrame) / (use.EndFrame - use.StartFrame));
            SkillAnimationKey = key;
            SkillAnimationPhase = phase;
            _animationPlayer.ApplySkill(key, phase, deltaTime, snap, startFrame: use.StartFrame);
            return true;
        }
        return false;
    }

    private ItemThrowState ReadThrowPresentation(out double frame)
    {
        if (Timeline != null)
        {
            frame = Timeline.PlaybackFrame;
            var state = Timeline.Current;
            return state.Health > 0f && state.LastDamageFrame <= state.ItemThrow.DamageFrame ? state.ItemThrow : default;
        }
        frame = Actor.World.Frame;
        bool local = Actor.World.LocalActorId != 0 && Actor.Id == Actor.World.LocalActorId;
        return local && _inventory != null && _combatState?.IsDead != true
            && (_combatState == null || _combatState.LastDamageFrame <= _inventory.Throw.DamageFrame)
                ? _inventory.Throw : default;
    }

    private bool ApplyThrowPresentation(ItemThrowState throwing, double frame, float deltaTime, bool snap)
    {
        string key = throwing.Phase == ItemThrowPhase.Prepare ? ThrowPrepareAnimation
            : throwing.Phase == ItemThrowPhase.Hold ? ThrowHoldAnimation
            : throwing.Phase == ItemThrowPhase.Release ? ThrowAnimation : null;
        if (key == null || frame < throwing.PhaseStartFrame) return false;
        foreach (var binding in animationSet.SkillAnimations)
        {
            if (binding.Key != key) continue;
            AnimationClip clip = animationSet.ResolveClip(binding.Clip);
            // EndFrame 只量化共享阶段边界；原片段按自己的秒长播放，末端最多保持不足一 Tick。
            float end = binding.ClipEndNormalized <= 0f ? 1f : binding.ClipEndNormalized;
            float phase = (float)((frame - throwing.PhaseStartFrame) / (clip.length * end * RootProc.FixedTickRate));
            SkillAnimationKey = key;
            SkillAnimationPhase = phase;
            _animationPlayer.ApplySkill(key, phase, deltaTime, snap, startFrame: throwing.StartFrame);
            return true;
        }
        return false;
    }

    internal bool TryGetThrowableReleaseHand(long itemId, long releaseFrame, out Vector3 position)
    {
        if (throwableHandoff == (itemId, releaseFrame))
        {
            position = handSocket.position;
            return true;
        }
        position = default;
        return false;
    }

    private void ApplyHeldThrowablePresentation(ItemThrowState throwing, double frame, bool snap)
    {
        bool holding = throwing.Phase != ItemThrowPhase.None && frame >= throwing.StartFrame
            && !(throwing.Released && frame >= throwing.ReleaseFrame);
        if (!holding)
        {
            if (!snap && throwing.Released && heldThrowable != null && heldThrowableId == throwing.ItemId
                && heldThrowableStart == throwing.StartFrame)
                throwableHandoff = (throwing.ItemId, throwing.ReleaseFrame);
            ClearHeldThrowable();
            return;
        }
        if (heldThrowable != null && heldThrowableId == throwing.ItemId && heldThrowableStart == throwing.StartFrame) return;
        ClearHeldThrowable();
        string prefabKey = null;
        foreach (var module in Actor.World.Items.Get(throwing.ItemKey).Modules)
            if (module is ThrowableItemModuleConfig config) { prefabKey = config.PrefabKey; break; }
        if (string.IsNullOrEmpty(prefabKey)) return;
        heldThrowable = Instantiate(prefabs.Get(prefabKey), handSocket, false);
        heldThrowable.name = throwing.ItemKey + " (Held)";
        heldThrowable.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        heldThrowableId = throwing.ItemId;
        heldThrowableStart = throwing.StartFrame;
    }

    private void ClearHeldThrowable()
    {
        if (heldThrowable != null)
        {
            heldThrowable.SetActive(false);
            if (Application.isPlaying) Destroy(heldThrowable);
            else DestroyImmediate(heldThrowable);
        }
        heldThrowable = null;
        heldThrowableId = 0;
        heldThrowableStart = 0;
    }

    public void ResetPresentation()
    {
        throwableHandoff = default;
        ClearHeldThrowable();
    }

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
        ResetPresentation();
        if (equippedWeapon != null) equippedWeapon.Release();
        equippedWeapon = null;
        presentedWeaponPrefabKey = null;
        prefabs = null;
        _confirmedSkill = null;
        _confirmedSkillSnapshot = null;
        ConfirmedReactions = null;
        _animationPlayer?.Dispose();
        _animationPlayer = null;
    }

    private void OnDestroy() => Dispose();
}
