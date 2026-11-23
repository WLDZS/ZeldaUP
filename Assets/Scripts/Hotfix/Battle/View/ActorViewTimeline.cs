using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.Skills;

/// <summary>按确认历史播放远端状态，并为本地角色保留已确认受击的补播记录。</summary>
public sealed class ActorViewTimeline
{
    public readonly struct Reaction
    {
        public readonly long Frame, SourceActorId, EndFrame;
        public readonly int ModuleIndex;
        public Reaction(long frame, long sourceActorId, int moduleIndex, long endFrame)
        { Frame = frame; SourceActorId = sourceActorId; ModuleIndex = moduleIndex; EndFrame = endFrame; }
        public bool SameHit(Reaction other) => Frame == other.Frame && SourceActorId == other.SourceActorId
            && ModuleIndex == other.ModuleIndex;
    }

    public struct DiscreteState
    {
        public Vector3 MoveDirection;
        public bool IsGrounded, IsLaunched;
        internal byte[] SkillSnapshot;
        public bool WeaponDrawn;
        public string WeaponKey, WeaponPrefabKey;
        public WeaponKind WeaponKind;
        public bool RunPressed;
        public Reaction Reaction;
        public long LastDamageFrame;
        public float Health, MaxHealth;
        public bool HasCombatState, IsLowHealth, IsInvulnerable, IsStaminaExhausted;
        public ItemUseState ItemUse;
        public SupplyKind SupplyKind;
        public ItemThrowState ItemThrow;
    }

    public readonly struct State
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly Vector3 Velocity;
        public readonly float SkillTickFraction;
        public readonly DiscreteState Data;

        public State(Vector3 position, Quaternion rotation, Vector3 velocity, DiscreteState data, float skillTickFraction = 0f)
        {
            Position = position;
            Rotation = rotation;
            Velocity = velocity;
            Data = data;
            SkillTickFraction = skillTickFraction;
        }
    }

    private readonly struct Sample
    {
        public readonly long Frame;
        public readonly State State;

        public Sample(long frame, State state) { Frame = frame; State = state; }
    }

    // 播放频率与待播样本
    private readonly int tickRate;
    private readonly Fix64 maxHealth;
    private readonly Queue<Sample> future = new Queue<Sample>();

    // 这些实例只解析状态，不登记到管理器，也不参与 Actor 生命周期。
    private readonly TransformComp transformState = new TransformComp();
    private readonly PlayerMoveComp movementState = new PlayerMoveComp();
    private readonly InputStateComp inputState = new InputStateComp();
    private readonly CharacterControllerComp controllerState = new CharacterControllerComp();
    private readonly CombatStateComp reactionState = new CombatStateComp();
    private ActorBase skillOwner;
    private SkillComp skillReader;
    private byte[] decodedSkillSnapshot;

    // 播放游标与当前状态
    private Sample previous;
    private long latestFrame = -1;
    private double cursor;
    private bool initialized;
    private long baselineFrame;
    private Reaction playingLocalReaction;
    private readonly HashSet<(long Frame, long Source, int Module)> displayedLocalReactions
        = new HashSet<(long, long, int)>();

    public State Current { get; private set; }
    public long ReferenceFrame => initialized ? (long)System.Math.Floor(cursor) : 0;
    public double PlaybackFrame => initialized ? cursor : 0;
    public ItemUseState ActiveSupply
    {
        get
        {
            var state = Current.Data;
            var use = state.ItemUse;
            return use.ItemId != 0 && state.Health > 0f && state.LastDamageFrame <= use.DamageFrame
                && cursor >= use.StartFrame && cursor < use.EndFrame ? use : default;
        }
    }

    internal bool PlaysHistory { get; }

    public ActorViewTimeline(int tickRate, Fix64 maxHealth = default, bool playsHistory = true)
    {
        this.tickRate = tickRate;
        this.maxHealth = maxHealth;
        PlaysHistory = playsHistory;
    }

    public State? Push(long frame, ActorSnapshot snapshot, ConfirmedInventory inventory)
    {
        if (frame <= latestFrame) return null;

        var sample = new Sample(frame, ReadState(snapshot, frame, inventory));
        latestFrame = frame;
        if (!PlaysHistory) return sample.State;
        if (!initialized)
        {
            baselineFrame = frame;
            initialized = true;
            previous = sample;
            cursor = frame;
            Current = sample.State;
            return sample.State;
        }

        future.Enqueue(sample);
        while (future.Count > 64)
        {
            previous = future.Dequeue();
            if (cursor < previous.Frame)
            {
                cursor = previous.Frame;
                Current = previous.State;
            }
        }
        return sample.State;
    }

    /// <summary>本地优先显示当前技能；只补播确认历史中从未显示过的受击。</summary>
    public State? SelectLocalReaction(Reaction currentReaction)
    {
        if (currentReaction.Frame > 0 && currentReaction.EndFrame == 0)
        {
            displayedLocalReactions.Add((currentReaction.Frame, currentReaction.SourceActorId, currentReaction.ModuleIndex));
            playingLocalReaction = default;
            return null;
        }

        Reaction reaction = Current.Data.Reaction;
        if (!initialized || reaction.Frame <= baselineFrame || reaction.EndFrame != 0
            || Current.Data.SkillSnapshot == null)
        {
            playingLocalReaction = default;
            return null;
        }
        var key = (reaction.Frame, reaction.SourceActorId, reaction.ModuleIndex);
        if (!playingLocalReaction.SameHit(reaction) && !displayedLocalReactions.Add(key)) return null;
        playingLocalReaction = reaction;
        return Current;
    }

    private State ReadState(ActorSnapshot snapshot, long frame, ConfirmedInventory inventory)
    {
        Vector3 position = Vector3.zero, velocity = Vector3.zero;
        Quaternion rotation = Quaternion.identity;
        bool grounded = true;
        Fix64 health = Fix64.Zero;
        var state = new DiscreteState
        {
            WeaponKey = "",
            WeaponPrefabKey = "",
            MaxHealth = maxHealth.ToFloat(),
            ItemUse = inventory.Use,
            SupplyKind = inventory.Use.ItemId != 0 ? inventory.Supply.Kind : default,
            ItemThrow = inventory.Throw
        };
        foreach (CompSnapshot component in snapshot.Components)
        {
            switch (component.Type)
            {
                case nameof(TransformComp):
                    Read(transformState, component.Data);
                    position = ToVector(transformState.Position);
                    FixQuaternion value = transformState.Rotation;
                    rotation = new Quaternion(value.X.ToFloat(), value.Y.ToFloat(),
                        value.Z.ToFloat(), value.W.ToFloat());
                    break;
                case nameof(PlayerMoveComp):
                    Read(movementState, component.Data);
                    velocity = ToVector(movementState.Velocity);
                    state.IsLaunched = movementState.IsLaunched;
                    break;
                case nameof(InputStateComp):
                    Read(inputState, component.Data);
                    state.MoveDirection = new Vector3(inputState.Input.MoveX.ToFloat(), 0f, inputState.Input.MoveZ.ToFloat());
                    state.RunPressed = inputState.Input.RunPressed;
                    break;
                case nameof(CharacterControllerComp):
                    Read(controllerState, component.Data);
                    grounded = controllerState.IsGrounded;
                    break;
                case nameof(SkillComp):
                    state.SkillSnapshot = component.Data;
                    break;
                case nameof(WeaponComp):
                    using (var stream = new MemoryStream(component.Data, false))
                    using (var reader = new BinaryReader(stream))
                    {
                        var equipped = WeaponSnapshot.Read(reader);
                        if (stream.Position != stream.Length || equipped.EquippedItemId < 0
                            || equipped.EquippedItemId == 0 && equipped.IsDrawn)
                            throw new InvalidDataException("确认装备快照无效。");
                        if (equipped.EquippedItemId == 0) break;
                        var weapon = inventory.Weapon;
                        if (equipped.EquippedItemId != weapon.Id)
                            throw new InvalidDataException("确认装备没有对应的容器武器物品。");
                        state.WeaponDrawn = equipped.IsDrawn;
                        state.WeaponKey = weapon.Item.Key;
                        state.WeaponPrefabKey = weapon.Module.PrefabKey;
                        state.WeaponKind = weapon.Module.Kind;
                    }
                    break;
                case nameof(CombatStateComp):
                    Read(reactionState, component.Data);
                    state.HasCombatState = true;
                    state.Reaction = new Reaction(reactionState.ReactionFrame, reactionState.SourceActorId,
                        reactionState.ModuleIndex, reactionState.EndFrame);
                    state.LastDamageFrame = reactionState.LastDamageFrame;
                    health = reactionState.Health;
                    state.IsInvulnerable = reactionState.IsInvulnerableAt(frame);
                    state.IsStaminaExhausted = reactionState.IsStaminaExhausted;
                    break;
            }
        }

        state.IsGrounded = grounded && !state.IsLaunched;
        state.Health = health.ToFloat();
        state.IsLowHealth = CombatStateComp.IsHealthLow(health, maxHealth);
        return new State(position, rotation, velocity, state);
    }

    // 同一显示样本由动画和提示共享解码，解析用组件不参与 Actor 生命周期。
    internal Skill ReadSkill(ActorBase actor, in State sample)
    {
        byte[] snapshot = sample.Data.SkillSnapshot;
        if (snapshot == null) return null;
        if (!ReferenceEquals(skillOwner, actor))
        {
            skillOwner = actor;
            skillReader = new SkillComp();
            skillReader.Init(actor);
            decodedSkillSnapshot = null;
        }
        if (!ReferenceEquals(snapshot, decodedSkillSnapshot))
        {
            using var stream = new MemoryStream(snapshot, false);
            using var reader = new BinaryReader(stream);
            skillReader.ReadSnapshot(reader);
            if (stream.Position != stream.Length) throw new InvalidDataException("技能表现快照长度不匹配。");
            decodedSkillSnapshot = snapshot;
        }
        return skillReader.CurrentSkill;
    }

    public void Advance(float deltaTime)
    {
        if (!initialized) return;

        double target = System.Math.Max(previous.Frame, latestFrame - 2);
        double rate = target - cursor > 8 ? 1.05 : 1;
        cursor = System.Math.Min(target, cursor + System.Math.Max(0f, deltaTime) * tickRate * rate);
        while (future.Count > 0 && future.Peek().Frame <= cursor)
            previous = future.Dequeue();
        // 播放游标越过且已不再使用的受击身份可释放。
        Reaction currentReaction = previous.State.Data.Reaction;
        displayedLocalReactions.RemoveWhere(value => value.Frame < previous.Frame
            && (value.Frame != currentReaction.Frame || value.Source != currentReaction.SourceActorId
                || value.Module != currentReaction.ModuleIndex));

        if (future.Count == 0)
            Current = previous.State;
        else
        {
            Sample next = future.Peek();
            float fraction = (float)((cursor - previous.Frame) / (next.Frame - previous.Frame));
            Current = new State(Vector3.Lerp(previous.State.Position, next.State.Position, fraction),
                Quaternion.Slerp(previous.State.Rotation, next.State.Rotation, fraction),
                Vector3.Lerp(previous.State.Velocity, next.State.Velocity, fraction),
                previous.State.Data, Mathf.Clamp01((float)(cursor - previous.Frame)));
        }
    }

    private static void Read(ISnapshotComp component, byte[] data)
    {
        using (var stream = new MemoryStream(data, false))
        using (var reader = new BinaryReader(stream))
            component.ReadSnapshot(reader);
    }

    private static Vector3 ToVector(FixVector3 value) =>
        new Vector3(value.X.ToFloat(), value.Y.ToFloat(), value.Z.ToFloat());
}
