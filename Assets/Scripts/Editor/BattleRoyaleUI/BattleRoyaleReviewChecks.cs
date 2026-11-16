using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using UnityEditor;
using Zelda.Client;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Math;
using Zelda.Simulation.Skills;
using Zelda.Simulation.Snapshots;

namespace Zelda.Editor.BattleRoyaleUI
{
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class BattleRoyaleReviewChecks
{
    private static readonly List<string> checks = new List<string>();
    private static readonly ItemLibrary items = new ItemLibrary(new[] {
        new ItemConfig("supply", "supply", new SupplyItemModuleConfig(SupplyKind.Stamina, 9, Fix64.One.RawValue)),
        new ItemConfig("bomb", "bomb", new ThrowableItemModuleConfig(ThrowableKind.Bomb, 77, 256,
            Fix64.FromInt(3).RawValue, Fix64.FromInt(25).RawValue, Fix64.FromInt(10).RawValue,
            Fix64.FromInt(5).RawValue, Fix64.FromInt(10).RawValue))
    }, new SkillLibrary(Array.Empty<SkillConfig>()));

    public static int Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("审查回归只在编辑态运行。");
        checks.Clear();
        CheckReturnCapability();
        CheckItemTimeline();
        CheckThrowTimeline();
        CheckThrowDistribution();
        string output = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,
            "../../work/implementation/battle_royale_v1/C-compile/review-checks.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, JsonConvert.SerializeObject(new { passed = true, count = checks.Count, checks }, Formatting.Indented));
        Console.WriteLine($"C review: {checks.Count} passed; no Play, VFX component or network.");
        return 0;
    }

    public static int RunManaged()
    {
        checks.Clear();
        CheckReturnCapability();
        CheckThrowDistribution();
        var timeline = Timeline();
        var use = new ItemUseState(1, 101, 110, 0, 0, 0);
        timeline.Push(105, Actor(105, use), 103);
        Check(timeline.Current.ItemUse.ItemId == 1 && timeline.Current.SupplyKind == SupplyKind.Stamina
            && timeline.PlaybackFrame == 105 && timeline.Current.ThrowFrame == 0,
            "R4 真实快照持续补给恢复与旧投掷过滤不依赖VFX");
        timeline.Push(106, Actor(106), 106); timeline.Push(107, Actor(107, damage: 107), 106);
        Check(timeline.Current.ItemUse.ItemId == 1 && timeline.Current.ThrowFrame == 0
            && timeline.Current.Position.x == 105 && timeline.Current.LastDamageFrame == 0,
            "R4 批量入队不提前改变当前动作/中断/位置");
        string output = Path.GetFullPath("work/implementation/battle_royale_v1/C-compile/review-managed-checks.json");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, JsonConvert.SerializeObject(new { passed = true, count = checks.Count, checks }, Formatting.Indented));
        Console.WriteLine($"C managed review: {checks.Count} passed; native cursor checks require B's Editor runner.");
        return 0;
    }

    private static void CheckReturnCapability()
    {
        // 不构造原生MonoBehaviour；仅对实际托管流程与公开能力属性进行隔离检查。
        var bootstrap = (ClientBootstrap)RuntimeHelpers.GetUninitializedObject(typeof(ClientBootstrap));
        using (var flow = new ClientGameFlow())
        {
            typeof(ClientBootstrap).GetProperty("Flow").SetValue(bootstrap, flow);
            flow.CompleteBoot(); flow.EnterLobby(); flow.EnterRoom(); flow.BeginBattleLoading();
            Check(bootstrap.CanReturnToRoom, "R3 加载阶段开放同一返回能力");
            flow.EnterBattle(); Check(bootstrap.CanReturnToRoom, "R3 战斗阶段开放同一返回能力");
            flow.EnterSettlement(); Check(bootstrap.CanReturnToRoom, "R3 结算阶段HUD可用的返回能力为真");
            var returning = typeof(ClientBootstrap).GetField("returning", BindingFlags.Instance | BindingFlags.NonPublic);
            returning.SetValue(bootstrap, true);
            Check(!bootstrap.CanReturnToRoom, "R3 返回中拒绝再次提交");
            returning.SetValue(bootstrap, false);
            flow.BeginReturning(); Check(!bootstrap.CanReturnToRoom, "R3 Returning流程阶段拒绝再次提交");
            flow.CompleteReturning(true); Check(!bootstrap.CanReturnToRoom, "R3 回到房间后不再开放战斗返回");
        }
    }

    private static void CheckItemTimeline()
    {
        var timeline = Timeline();
        timeline.Push(100, Actor(100));
        var use = new ItemUseState(1, 101, 110, 0, 0, 0);
        timeline.Push(101, Actor(101, use));
        timeline.Push(102, Actor(102, use));
        timeline.Push(103, Actor(103, damage: 103));
        timeline.Push(104, Actor(104, damage: 103));
        timeline.Push(105, Actor(105, damage: 103));
        Check(timeline.Current.ItemUse.ItemId == 0 && timeline.Current.LastDamageFrame == 0
            && timeline.Current.Position.x == 100, "R4 批量确认不会提前更新播放中的动作/伤害/位置");
        timeline.Advance(1f / 64);
        Check(timeline.PlaybackFrame == 101 && timeline.Current.Position.x == 101
            && timeline.Current.ItemUse.ItemId == 1 && timeline.Current.SupplyKind == SupplyKind.Stamina
            && timeline.Current.LastDamageFrame == 0, "R4 同一101游标显示供给/位置且不提前受击中断");
        timeline.Advance(.5f / 64);
        Check(timeline.PlaybackFrame == 101.5 && timeline.Current.Position.x == 101.5f
            && timeline.Current.ItemUse.StartFrame == 101, "R4 小数游标同时推进位置和补给相位");
        timeline.Advance(1.5f / 64);
        Check(timeline.PlaybackFrame == 103 && timeline.Current.Position.x == 103
            && timeline.Current.ItemUse.ItemId == 0 && timeline.Current.LastDamageFrame == 103,
            "R4 受击中断与位置在103游标同时生效");
        var restored = Timeline();
        restored.Push(106, Actor(106, use));
        Check(restored.Current.ItemUse.ItemId == 1 && restored.PlaybackFrame == 106,
            "R4 完整恢复持续补给从新基准相位恢复而非从头播放");
    }

    private static void CheckThrowTimeline()
    {
        var timeline = Timeline();
        timeline.Push(100, Actor(100), 90);
        Check(timeline.Current.ThrowFrame == 0, "R4/R5 首基准忽略旧投掷身份");
        timeline.Push(101, Actor(101), 101);
        timeline.Push(102, Actor(102), 101);
        timeline.Push(103, Actor(103, damage: 103), 101);
        timeline.Push(104, Actor(104, damage: 103));
        timeline.Push(105, Actor(105, damage: 103));
        Check(timeline.Current.ThrowFrame == 0, "R4 批量新投掷不早于角色游标播放");
        timeline.Advance(1f / 64);
        Check(timeline.Current.ThrowFrame == 101 && timeline.Current.Position.x == 101
            && timeline.Current.LastDamageFrame == 0, "R4/R5 无Effects组件的新投掷随101游标到达身体状态");
        timeline.Push(105, Actor(999), 105);
        Check(timeline.Current.ThrowFrame == 101 && timeline.PlaybackFrame == 101,
            "R4 重复确认不改动作身份或重置游标");
        timeline.Advance(2f / 64);
        Check(timeline.Current.ThrowFrame == 101 && timeline.Current.LastDamageFrame == 103,
            "R4 已播放投掷与中断伤害共用103游标");
        var restored = Timeline();
        restored.Push(104, Actor(104), 101);
        restored.Push(105, Actor(105), 101);
        restored.Push(106, Actor(106), 101);
        restored.Push(107, Actor(107), 101);
        restored.Advance(1f / 64);
        Check(restored.Current.ThrowFrame == 0, "R4/R5 全量恢复后仍存在的投掷物不重播身体动作");
        var gaps = Timeline();
        gaps.Push(100, Actor(100)); gaps.Push(104, Actor(104), 102); gaps.Push(106, Actor(106), 102);
        gaps.Advance(4f / 64);
        Check(gaps.PlaybackFrame == 104 && gaps.Current.ThrowFrame == 102,
            "R4 缺帧补入保留真实投出帧，不从收到帧重新起算");
    }

    private static void CheckThrowDistribution()
    {
        var snapshot = new WorldSnapshot { Frame = 105, ItemActions = Projectiles((2, 7, 101), (3, 7, 104), (4, 9, 103)) };
        Dictionary<long, long> frames = ReadThrowFrames(snapshot);
        Check(frames.Count == 2 && frames[7] == 104 && frames[9] == 103,
            "R5 角色确认入口独立从A快照解析每个来源最新投掷，无VFX依赖");
        Check(ReadThrowFrames(new WorldSnapshot()).Count == 0,
            "R5 无投掷时确认入口不制造动作身份");
    }

    private static Dictionary<long, long> ReadThrowFrames(WorldSnapshot snapshot)
        => (Dictionary<long, long>)typeof(ActorViews).GetMethod("ReadThrowFrames", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { snapshot, items });

    private static ActorViewTimeline Timeline() => new ActorViewTimeline(64, Fix64.FromInt(100), items);

    private static ActorSnapshot Actor(int position, ItemUseState use = default, long damage = 0)
    {
        var transform = new TransformComp { Position = new FixVector3(Fix64.FromInt(position), Fix64.Zero, Fix64.Zero) };
        var combat = new CombatStateComp();
        combat.ApplyConfig(new CompConfig { CombatState = new CombatStateConfig { HitSkillKey = "fixture-hit" } });
        combat.Init(null);
        if (damage != 0) combat.ApplyDamage(Fix64.One, damage);
        using (var inventory = new InventoryComp())
        {
            if (use.ItemId != 0)
            {
                typeof(InventoryComp).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(inventory, new object[] { items.Create(use.ItemId, "supply") });
                typeof(InventoryComp).GetProperty("Use").SetValue(inventory, use);
            }
            return new ActorSnapshot(7, "test") { Components = new[] { Component(transform), Component(combat), Component(inventory) } };
        }
    }

    private static CompSnapshot Component(ISnapshotComp component)
    {
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) component.WriteSnapshot(writer);
            return new CompSnapshot(component.GetType().Name, stream.ToArray());
        }
    }

    private static byte[] Projectiles(params (long ItemId, long ActorId, long Spawn)[] entries)
    {
        var actions = new ItemActionSystem(null);
        var projectiles = (IDictionary)typeof(ItemActionSystem).GetField("projectiles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(actions);
        try
        {
            foreach (var entry in entries)
            {
                var state = (ThrownItemState)Activator.CreateInstance(typeof(ThrownItemState), BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new object[] { items.Create(entry.ItemId, "bomb"), entry.ActorId, entry.Spawn, entry.Spawn + 77,
                        FixVector3.Zero, FixVector3.Zero }, null);
                projectiles.Add(entry.ItemId, state);
            }
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) actions.WriteSnapshot(writer);
                return stream.ToArray();
            }
        }
        finally { foreach (ThrownItemState state in projectiles.Values) state.Item.Dispose(); }
    }

    private static void Check(bool pass, string description)
    {
        if (!pass) throw new InvalidOperationException(description);
        checks.Add(description);
        Console.WriteLine("PASS " + description);
    }
}
}
