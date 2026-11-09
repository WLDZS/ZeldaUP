using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Skills;

/// <summary>通过 ActorView 绑定 Actor，将逻辑状态交给独立动画状态与 Animator 播放器。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class PlayerAnimView : ActorView, IDisposable
{
    [Serializable]
    public sealed class MeleeWeaponBinding
    {
        public string Key;
        public Transform Weapon;
        public Transform StoredSocket;
        public GameObject Sheath;
    }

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

    [SerializeField, InspectorName("武器")]
    private Transform weapon;

    [SerializeField, InspectorName("手部挂点")]
    private Transform handSocket;

    [SerializeField, InspectorName("收刀挂点")]
    private Transform sheathSocket;

    [SerializeField, InspectorName("近战武器模型与挂点")]
    private MeleeWeaponBinding[] weapons = Array.Empty<MeleeWeaponBinding>();

    private readonly Dictionary<string, MeleeWeaponBinding> weaponBindings = new(StringComparer.Ordinal);
    private Transform equippedWeapon;
    private string presentedWeaponKey;

    internal Transform Weapon => equippedWeapon != null ? equippedWeapon : weapon;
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
    private bool _weaponConfigured;

    // 独立组件解析时间线选出的确认/受击预测快照，只读取，不推进技能。
    private SkillComp _confirmedSkill;
    private byte[] _confirmedSkillSnapshot;

    /// <summary>本地只从此时间线补播漏过的权威受击；移动、朝向和普通技能仍读预测头。</summary>
    public ActorViewTimeline ConfirmedReactions { get; internal set; }

    // 角色独立的播放状态
    private PlayerAnimState _state;
    private AnimatorPlayer _animationPlayer;

    public override void Init(ActorBase actor)
    {
        _player = actor.Components.Get<PlayerComp>();
        _movement = actor.Components.Get<PlayerMoveComp>();
        _input = actor.Components.Get<InputStateComp>();
        _logicTransform = actor.Components.Get<TransformComp>();
        _skill = actor.Components.Get<SkillComp>();
        _combatState = actor.Components.Get<CombatStateComp>();
        _weaponState = actor.Components.Get<WeaponComp>();
        weaponBindings.Clear();
        foreach (var binding in weapons) weaponBindings.Add(binding.Key, binding);
        presentedWeaponKey = null;
        // 旧预制体三个引用都未配置时沿用旧表现；只配置一部分属于装配错误。
        _weaponConfigured = weapon != null || handSocket != null || sheathSocket != null;
        if (_weaponConfigured && (weapon == null || handSocket == null || sheathSocket == null || _weaponState == null))
            throw new InvalidOperationException("武器表现需要完整的武器、手部与收刀挂点，以及 WeaponComp。 ");
        _confirmedSkill = null;
        _confirmedSkillSnapshot = null;
        if (_skill != null)
        {
            _confirmedSkill = new SkillComp();
            _confirmedSkill.ApplyConfig(new CompConfig { SkillGraphKey = _skill.StateMachine?.Config.Key });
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
        ApplyWeaponPresentation();
        _animationPlayer.Apply(frame, deltaTime);
        ApplySkillPresentation(deltaTime, snapFacing);
    }

    private void ApplyWeaponPresentation()
    {
        // 控制关系尚未确定或远端没有确认时间线时，不能读取远端预测头的武器状态。
        bool local = Actor.World.LocalActorId != 0 && Actor.Id == Actor.World.LocalActorId;
        bool drawn = Timeline != null ? Timeline.Current.WeaponDrawn
            : local && _weaponState != null && _weaponState.IsDrawn;
        string key = Timeline != null ? Timeline.Current.WeaponKey ?? "" : local ? _weaponState?.Equipped?.Key ?? "" : "";
        WeaponKind kind = Timeline != null ? Timeline.Current.WeaponKind : local ? _weaponState?.Equipped?.Kind ?? default : default;
        if (weaponBindings.Count > 0)
        {
            if (presentedWeaponKey != key)
            {
                foreach (var binding in weapons)
                {
                    binding.Weapon.gameObject.SetActive(false);
                    if (binding.Sheath != null) binding.Sheath.SetActive(false);
                    // 隐藏装备归回固定层级，尸体按路径复制时才能同步所有旧模型的状态。
                    binding.Weapon.SetParent(binding.StoredSocket, false);
                    binding.Weapon.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    binding.Weapon.localScale = Vector3.one;
                }
                equippedWeapon = null;
                if (key.Length != 0)
                {
                    var selected = weaponBindings[key];
                    equippedWeapon = selected.Weapon;
                    equippedWeapon.gameObject.SetActive(true);
                    if (selected.Sheath != null) selected.Sheath.SetActive(true);
                }
                presentedWeaponKey = key;
            }
            if (equippedWeapon != null)
            {
                Transform target = drawn ? handSocket : weaponBindings[key].StoredSocket;
                if (equippedWeapon.parent != target)
                {
                    equippedWeapon.SetParent(target, false);
                    equippedWeapon.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    equippedWeapon.localScale = Vector3.one;
                }
            }
        }
        else if (_weaponConfigured)
        {
            Transform target = drawn ? handSocket : sheathSocket;
            if (weapon.parent != target)
            {
                weapon.SetParent(target, false);
                weapon.localPosition = Vector3.zero;
                weapon.localRotation = Quaternion.identity;
                weapon.localScale = Vector3.one;
            }
        }
        var direction = Timeline != null ? Timeline.Current.MoveDirection
            : local ? new Vector3(_input.MoveX.ToFloat(), 0f, _input.MoveZ.ToFloat()) : Vector3.zero;
        bool run = Timeline != null ? Timeline.Current.RunPressed : local && _input.RunPressed;
        // 模拟摇杆保留幅度；键盘走路映射到低输入侧，Shift 跑步映射到全幅度。
        float amount = Mathf.Clamp01(direction.magnitude) * (run ? 1f : 0.5f);
        _animationPlayer.ApplyWeapon(drawn, amount, kind);
    }

    private void ApplySkillPresentation(float deltaTime, bool snap)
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
                    _animationPlayer.ApplySkill(animation.Config.AnimationKey, phase, deltaTime, snap, loopPhase, hadMoveInput);
                    return;
                }
        }
        SkillAnimationKey = null;
        _animationPlayer.ApplySkill(null, 0f, deltaTime, snap);
    }

    public void Dispose()
    {
        SkillAnimationKey = null;
        _state = null;
        _skill = null;
        _combatState = null;
        _weaponState = null;
        _weaponConfigured = false;
        _confirmedSkill = null;
        _confirmedSkillSnapshot = null;
        ConfirmedReactions = null;
        _animationPlayer?.Dispose();
        _animationPlayer = null;
    }

    private void OnDestroy() => Dispose();
}
