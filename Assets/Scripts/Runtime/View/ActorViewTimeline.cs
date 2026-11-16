using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;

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
        public readonly bool IsStaminaExhausted;
        public readonly ItemUseState ItemUse;
        public readonly SupplyKind SupplyKind;
        public readonly long ThrowFrame;

        public State(Vector3 position, Quaternion rotation, Vector3 velocity,
            Vector3 moveDirection, bool isGrounded, byte[] skillSnapshot = null, float skillTickFraction = 0f,
            bool weaponDrawn = false, bool runPressed = false, Reaction reaction = default, long lastDamageFrame = 0,
            float health = 0f, float maxHealth = 0f, bool isLowHealth = false, bool isInvulnerable = false,
            bool isLaunched = false, string weaponKey = "", Zelda.Simulation.Configs.WeaponKind weaponKind = default,
            string weaponPrefabKey = "", bool isStaminaExhausted = false,
            ItemUseState itemUse = default, SupplyKind supplyKind = default, long throwFrame = 0)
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
            IsStaminaExhausted = isStaminaExhausted;
            ItemUse = itemUse;
            SupplyKind = supplyKind;
            ThrowFrame = throwFrame;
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
    private readonly ItemLibrary items;
    private readonly Queue<Sample> future = new Queue<Sample>();

    // 这些实例只解析状态，不登记到管理器，也不参与 Actor 生命周期。
    private readonly TransformComp transformState = new TransformComp();
    private readonly PlayerMoveComp movementState = new PlayerMoveComp();
    private readonly InputStateComp inputState = new InputStateComp();
    private readonly CharacterControllerComp controllerState = new CharacterControllerComp();
    private readonly CombatStateComp reactionState = new CombatStateComp();

    // 播放游标与当前状态
    private Sample previous;
    private long latestFrame;
    private double cursor;
    private bool initialized;
    private State confirmedState;
    private long baselineFrame;
    private long latestThrowFrame;
    private Reaction playingLocalReaction;
    private readonly HashSet<(long Frame, long Source, int Module)> displayedLocalReactions
        = new HashSet<(long, long, int)>();

    public State Current { get; private set; }
    public long ReferenceFrame => initialized ? (long)System.Math.Floor(cursor) : 0;
    public double PlaybackFrame => initialized ? cursor : 0;

    public ActorViewTimeline(int tickRate, Fix64 maxHealth = default, ItemLibrary items = null)
    { this.tickRate = tickRate; this.maxHealth = maxHealth; this.items = items; }

    public void Push(long frame, ActorSnapshot snapshot, long throwFrame = 0)
    {
        if (initialized && frame <= latestFrame) return;

        if (!initialized) baselineFrame = frame;
        // 新基准只恢复持续状态，不重播基准及更早已发生的投掷动作。
        if (throwFrame > baselineFrame && throwFrame <= frame)
            latestThrowFrame = System.Math.Max(latestThrowFrame, throwFrame);
        var sample = new Sample(frame, ReadState(snapshot, frame));
        latestFrame = frame;
        if (!initialized)
        {
            initialized = true;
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

    /// <summary>本地优先显示当前技能；只补播确认历史中从未显示过的受击。</summary>
    public State? SelectLocalReaction(Reaction currentReaction)
    {
        if (currentReaction.Frame > 0 && currentReaction.EndFrame == 0)
        {
            displayedLocalReactions.Add((currentReaction.Frame, currentReaction.SourceActorId, currentReaction.ModuleIndex));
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

    private State ReadState(ActorSnapshot snapshot, long frame)
    {
        var weapons = ReadInventory(snapshot, out ItemUseState use, out SupplyKind supplyKind);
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
        bool invulnerable = false, staminaExhausted = false;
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
                    using (var stream = new MemoryStream(component.Data, false))
                    using (var reader = new BinaryReader(stream))
                    {
                        var state = WeaponSnapshot.Read(reader);
                        if (stream.Position != stream.Length || state.EquippedItemId < 0
                            || state.EquippedItemId == 0 && state.IsDrawn)
                            throw new InvalidDataException("确认装备快照无效。");
                        if (state.EquippedItemId == 0) break;
                        if (!weapons.TryGetValue(state.EquippedItemId, out var weapon))
                            throw new InvalidDataException("确认装备没有对应的容器武器物品。");
                        weaponDrawn = state.IsDrawn;
                        weaponKey = weapon.Key;
                        weaponPrefabKey = weapon.Config.PrefabKey;
                        weaponKind = weapon.Config.Kind;
                    }
                    break;
                case nameof(CombatStateComp):
                    Read(reactionState, component.Data);
                    reaction = new Reaction(reactionState.ReactionFrame, reactionState.SourceActorId,
                        reactionState.ModuleIndex, reactionState.EndFrame);
                    damageFrame = reactionState.LastDamageFrame;
                    health = reactionState.Health;
                    invulnerable = reactionState.IsInvulnerableAt(frame);
                    staminaExhausted = reactionState.IsStaminaExhausted;
                    break;
            }
        }

        return new State(position, rotation, velocity, direction, grounded && !launched, skillSnapshot,
            weaponDrawn: weaponDrawn, runPressed: runPressed, reaction: reaction, lastDamageFrame: damageFrame,
            health: health.ToFloat(), maxHealth: maxHealth.ToFloat(),
            isLowHealth: CombatStateComp.IsHealthLow(health, maxHealth), isInvulnerable: invulnerable, isLaunched: launched,
            weaponKey: weaponKey, weaponKind: weaponKind, weaponPrefabKey: weaponPrefabKey,
            isStaminaExhausted: staminaExhausted, itemUse: use, supplyKind: supplyKind,
            throwFrame: latestThrowFrame);
    }

    private Dictionary<long, (string Key, WeaponItemModuleConfig Config)> ReadInventory(ActorSnapshot snapshot,
        out ItemUseState use, out SupplyKind supplyKind)
    {
        use = default;
        supplyKind = default;
        var definitions = new Dictionary<long, (string, WeaponItemModuleConfig)>();
        foreach (CompSnapshot component in snapshot.Components)
        {
            if (component.Type != nameof(InventoryComp)) continue;
            using (var stream = new MemoryStream(component.Data, false))
            using (var reader = new BinaryReader(stream))
            {
                var inventory = InventoryComp.ReadItems(reader, items, out _, out _, out _, out use);
                try
                {
                    if (stream.Position != stream.Length)
                        throw new InvalidDataException("确认物品容器快照长度不匹配。");
                    foreach (IItem item in inventory.Values)
                        if (item.GetModule<WeaponItemModule>() is WeaponItemModule weapon)
                            definitions.Add(item.Id, (item.Config.Key, weapon.Config));
                    if (use.ItemId != 0)
                        supplyKind = inventory[use.ItemId].GetModule<SupplyItemModule>().Config.Kind;
                }
                finally
                {
                    foreach (IItem item in inventory.Values) item.Dispose();
                }
            }
            break;
        }
        return definitions;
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
                previous.State.IsLaunched, previous.State.WeaponKey, previous.State.WeaponKind, previous.State.WeaponPrefabKey,
                previous.State.IsStaminaExhausted, previous.State.ItemUse, previous.State.SupplyKind,
                previous.State.ThrowFrame);
        }

        Current = confirmedState;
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
