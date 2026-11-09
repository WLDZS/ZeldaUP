using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;

/// <summary>远端常态播放确认历史；本地预测命中暂时覆盖受击表现，不修改模拟。</summary>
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

    public readonly struct State
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly Vector3 Velocity;
        public readonly Vector3 MoveDirection;
        public readonly bool IsGrounded;
        public readonly bool IsLaunched;
        public readonly byte[] SkillSnapshot;
        public readonly float SkillTickFraction;
        public readonly bool WeaponDrawn;
        public readonly string WeaponKey;
        public readonly string WeaponPrefabKey;
        public readonly Zelda.Simulation.Configs.WeaponKind WeaponKind;
        public readonly bool RunPressed;
        public readonly Reaction Reaction;
        public readonly long LastDamageFrame;
        public readonly float Health, MaxHealth;
        public readonly bool IsLowHealth;
        public readonly bool IsInvulnerable;

        public State(Vector3 position, Quaternion rotation, Vector3 velocity,
            Vector3 moveDirection, bool isGrounded, byte[] skillSnapshot = null, float skillTickFraction = 0f,
            bool weaponDrawn = false, bool runPressed = false, Reaction reaction = default, long lastDamageFrame = 0,
            float health = 0f, float maxHealth = 0f, bool isLowHealth = false, bool isInvulnerable = false,
            bool isLaunched = false, string weaponKey = "", Zelda.Simulation.Configs.WeaponKind weaponKind = default,
            string weaponPrefabKey = "")
        {
            Position = position;
            Rotation = rotation;
            Velocity = velocity;
            MoveDirection = moveDirection;
            IsGrounded = isGrounded;
            IsLaunched = isLaunched;
            SkillSnapshot = skillSnapshot;
            SkillTickFraction = skillTickFraction;
            WeaponDrawn = weaponDrawn;
            WeaponKey = weaponKey;
            WeaponPrefabKey = weaponPrefabKey;
            WeaponKind = weaponKind;
            RunPressed = runPressed;
            Reaction = reaction;
            LastDamageFrame = lastDamageFrame;
            Health = health;
            MaxHealth = maxHealth;
            IsLowHealth = isLowHealth;
            IsInvulnerable = isInvulnerable;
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
    private readonly WeaponComp weaponState = new WeaponComp();
    private readonly CombatStateComp reactionState = new CombatStateComp();

    // 播放游标与当前状态
    private Sample previous;
    private long latestFrame;
    private double cursor;
    private bool initialized;
    private State confirmedState, predictedState;
    private Reaction predictedReaction;
    private long predictionFrame, heldEndFrame;
    private bool wasPredicting;
    private Vector3 correctionOffset;
    private long baselineFrame;
    private Reaction playingLocalReaction;
    private readonly HashSet<(long Frame, long Source, int Module)> displayedLocalReactions
        = new HashSet<(long, long, int)>();

    public State Current { get; private set; }
    public bool IsPredictingReaction { get; private set; }
    public long ReferenceFrame => IsPredictingReaction ? predictionFrame
        : initialized ? (long)System.Math.Floor(cursor) : 0;

    public ActorViewTimeline(int tickRate, Fix64 maxHealth = default)
    { this.tickRate = tickRate; this.maxHealth = maxHealth; }

    public void Push(long frame, ActorSnapshot snapshot)
    {
        if (initialized && frame <= latestFrame) return;

        var sample = new Sample(frame, ReadState(snapshot, frame));
        latestFrame = frame;
        if (!initialized)
        {
            initialized = true;
            baselineFrame = frame;
            previous = sample;
            cursor = frame;
            Current = confirmedState = sample.State;
            return;
        }

        future.Enqueue(sample);
        while (future.Count > 64)
        {
            previous = future.Dequeue();
            if (cursor < previous.Frame)
            {
                cursor = previous.Frame;
                confirmedState = previous.State;
            }
        }
    }

    /// <summary>本地仍优先显示预测技能；只补播确认历史中从未显示过的受击。</summary>
    public State? SelectLocalReaction(Reaction prediction)
    {
        if (prediction.Frame > 0 && prediction.EndFrame == 0)
        {
            displayedLocalReactions.Add((prediction.Frame, prediction.SourceActorId, prediction.ModuleIndex));
            playingLocalReaction = default;
            return null;
        }

        Reaction reaction = confirmedState.Reaction;
        if (!initialized || reaction.Frame <= baselineFrame || reaction.EndFrame != 0
            || confirmedState.SkillSnapshot == null)
        {
            playingLocalReaction = default;
            return null;
        }
        var key = (reaction.Frame, reaction.SourceActorId, reaction.ModuleIndex);
        if (!playingLocalReaction.SameHit(reaction) && !displayedLocalReactions.Add(key)) return null;
        playingLocalReaction = reaction;
        return confirmedState;
    }

    /// <summary>每画面只读取重演后的最终状态；同一次命中不会因确认或重演重新开始。</summary>
    public void UpdatePrediction(long frame, long confirmedFrame, long localActorId,
        ActorSnapshot snapshot, ActorSnapshot endSnapshot = null)
    {
        if (snapshot == null)
        {
            IsPredictingReaction = false;
            return;
        }
        State state = ReadState(snapshot, frame);
        Reaction reaction = state.Reaction;
        bool sameHit = IsPredictingReaction && reaction.SameHit(predictedReaction);
        if (!sameHit)
        {
            // 已确认的旧受击由时间线播放；回滚修正命中时间时，仍可接续未确认的本地受击。
            IsPredictingReaction = localActorId != 0 && reaction.SourceActorId == localActorId
                && reaction.Frame > confirmedFrame;
            if (!IsPredictingReaction) return;
            heldEndFrame = 0;
        }
        predictedReaction = reaction;
        if (reaction.EndFrame == 0)
        {
            heldEndFrame = 0;
            predictionFrame = frame;
            predictedState = state;
        }
        else if (endSnapshot != null)
        {
            // 固定在受击（包括起身）结束帧，等待确认历史追到同一点再交回。
            heldEndFrame = predictionFrame = reaction.EndFrame;
            predictedState = ReadState(endSnapshot, reaction.EndFrame);
        }
        else if (heldEndFrame != reaction.EndFrame)
            IsPredictingReaction = false; // 完整历史已不可用时回到确认表现。
    }

    private State ReadState(ActorSnapshot snapshot, long frame)
    {
        Vector3 position = Vector3.zero, velocity = Vector3.zero, direction = Vector3.zero;
        Quaternion rotation = Quaternion.identity;
        bool grounded = true, launched = false;
        bool weaponDrawn = false;
        string weaponKey = "";
        string weaponPrefabKey = "";
        Zelda.Simulation.Configs.WeaponKind weaponKind = default;
        bool runPressed = false;
        byte[] skillSnapshot = null;
        Reaction reaction = default;
        long damageFrame = 0;
        Fix64 health = Fix64.Zero;
        bool invulnerable = false;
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
                    launched = movementState.IsLaunched;
                    break;
                case nameof(InputStateComp):
                    Read(inputState, component.Data);
                    direction = new Vector3(inputState.MoveX.ToFloat(), 0f, inputState.MoveZ.ToFloat());
                    runPressed = inputState.RunPressed;
                    break;
                case nameof(CharacterControllerComp):
                    Read(controllerState, component.Data);
                    grounded = controllerState.IsGrounded;
                    break;
                case nameof(SkillComp):
                    // 延迟交给独立的 SkillComp 读取，继续使用共享快照格式，不窥探字段偏移。
                    skillSnapshot = component.Data;
                    break;
                case nameof(WeaponComp):
                    Read(weaponState, component.Data);
                    weaponDrawn = weaponState.IsDrawn;
                    weaponKey = weaponState.Equipped?.Key ?? "";
                    weaponPrefabKey = weaponState.Equipped?.PrefabKey ?? "";
                    weaponKind = weaponState.Equipped?.Kind ?? default;
                    break;
                case nameof(CombatStateComp):
                    Read(reactionState, component.Data);
                    reaction = new Reaction(reactionState.ReactionFrame, reactionState.SourceActorId,
                        reactionState.ModuleIndex, reactionState.EndFrame);
                    damageFrame = reactionState.LastDamageFrame;
                    health = reactionState.Health;
                    invulnerable = reactionState.IsInvulnerableAt(frame);
                    break;
            }
        }

        return new State(position, rotation, velocity, direction, grounded && !launched, skillSnapshot,
            weaponDrawn: weaponDrawn, runPressed: runPressed, reaction: reaction, lastDamageFrame: damageFrame,
            health: health.ToFloat(), maxHealth: maxHealth.ToFloat(),
            isLowHealth: CombatStateComp.IsHealthLow(health, maxHealth), isInvulnerable: invulnerable, isLaunched: launched,
            weaponKey: weaponKey, weaponKind: weaponKind, weaponPrefabKey: weaponPrefabKey);
    }

    public void Advance(float deltaTime)
    {
        if (!initialized) return;

        double target = System.Math.Max(previous.Frame, latestFrame - 2);
        double rate = target - cursor > 8 ? 1.05 : 1;
        cursor = System.Math.Min(target, cursor + System.Math.Max(0f, deltaTime) * tickRate * rate);
        while (future.Count > 0 && future.Peek().Frame <= cursor)
            previous = future.Dequeue();
        // 播放游标越过且已不再使用的身份可释放，未确认的预测身份仍保留供去重。
        Reaction currentReaction = previous.State.Reaction;
        displayedLocalReactions.RemoveWhere(value => value.Frame < previous.Frame
            && (value.Frame != currentReaction.Frame || value.Source != currentReaction.SourceActorId
                || value.Module != currentReaction.ModuleIndex));

        if (future.Count == 0)
            confirmedState = previous.State;
        else
        {
            Sample next = future.Peek();
            float fraction = (float)((cursor - previous.Frame) / (next.Frame - previous.Frame));
            confirmedState = new State(Vector3.Lerp(previous.State.Position, next.State.Position, fraction),
                Quaternion.Slerp(previous.State.Rotation, next.State.Rotation, fraction),
                Vector3.Lerp(previous.State.Velocity, next.State.Velocity, fraction),
                previous.State.MoveDirection, previous.State.IsGrounded, previous.State.SkillSnapshot,
                (float)System.Math.Min(1d, System.Math.Max(0d, cursor - previous.Frame)), previous.State.WeaponDrawn,
                previous.State.RunPressed, previous.State.Reaction, previous.State.LastDamageFrame,
                previous.State.Health, previous.State.MaxHealth, previous.State.IsLowHealth, previous.State.IsInvulnerable,
                previous.State.IsLaunched, previous.State.WeaponKey, previous.State.WeaponKind, previous.State.WeaponPrefabKey);
        }

        if (IsPredictingReaction && heldEndFrame > 0 && cursor >= heldEndFrame)
            IsPredictingReaction = false;
        State targetState = IsPredictingReaction ? predictedState : confirmedState;
        float decay = Mathf.Exp(-System.Math.Max(0f, deltaTime) / 0.04f);
        Vector3 position;
        if (IsPredictingReaction)
            position = Vector3.Lerp(Current.Position, targetState.Position, 1f - decay);
        else
        {
            if (wasPredicting) correctionOffset = Current.Position - targetState.Position;
            correctionOffset *= decay;
            position = targetState.Position + correctionOffset;
        }
        wasPredicting = IsPredictingReaction;
        // 受击可以临时预测，远端装备仍沿确认历史展示，不能由预测头提前切换。
        Current = new State(position, targetState.Rotation, targetState.Velocity, targetState.MoveDirection,
            targetState.IsGrounded, targetState.SkillSnapshot, targetState.SkillTickFraction,
            confirmedState.WeaponDrawn, targetState.RunPressed, targetState.Reaction, targetState.LastDamageFrame,
            targetState.Health, targetState.MaxHealth, targetState.IsLowHealth, targetState.IsInvulnerable, targetState.IsLaunched,
            confirmedState.WeaponKey, confirmedState.WeaponKind, confirmedState.WeaponPrefabKey);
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
