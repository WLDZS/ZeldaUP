using System;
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
        CheckConfirmedInventory();
        CheckItemTimeline();
        CheckThrowTimeline();
        CheckThrowOwnership();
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
        CheckThrowOwnership();
        var timeline = Timeline();
        var use = new ItemUseState(1, 101, 110, 0, 0, 0);
        Push(timeline, 105, Actor(105, use));
        Check(timeline.Current.ItemUse.ItemId == 1 && timeline.Current.SupplyKind == SupplyKind.Stamina
            && timeline.PlaybackFrame == 105 && timeline.Current.ItemThrow.Phase == ItemThrowPhase.None,
            "R4 真实快照持续补给恢复与投掷阶段不依赖VFX");
        Push(timeline, 106, Actor(106)); Push(timeline, 107, Actor(107, damage: 107));
        Check(timeline.Current.ItemUse.ItemId == 1 && timeline.Current.ItemThrow.Phase == ItemThrowPhase.None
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
            flow.CompleteBoot(); flow.CompleteHotUpdate(); flow.EnterLobby(); flow.EnterRoom(); flow.BeginBattleLoading();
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
        Push(timeline, 100, Actor(100));
        var use = new ItemUseState(1, 101, 110, 0, 0, 0);
        Push(timeline, 101, Actor(101, use));
        Push(timeline, 102, Actor(102, use));
        Push(timeline, 103, Actor(103, damage: 103));
        Push(timeline, 104, Actor(104, damage: 103));
        Push(timeline, 105, Actor(105, damage: 103));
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
        Push(restored, 106, Actor(106, use));
        Check(restored.Current.ItemUse.ItemId == 1 && restored.PlaybackFrame == 106,
            "R4 完整恢复持续补给从新基准相位恢复而非从头播放");
    }

    private static void CheckThrowTimeline()
    {
        var timeline = Timeline();
        Push(timeline, 100, Actor(100));
        var prepare = Throw(ItemThrowPhase.Prepare, 101, 101, 0, 121);
        for (int frame = 101; frame <= 105; frame++) Push(timeline, frame, Actor(frame, throwing: prepare));
        Check(timeline.Current.ItemThrow.Phase == ItemThrowPhase.None, "投掷准备不早于角色游标显示");
        timeline.Advance(1f / 64);
        Check(timeline.Current.ItemThrow.Phase == ItemThrowPhase.Prepare && timeline.Current.Position.x == 101
            && timeline.Current.ItemThrow.StartFrame == 101, "投掷准备与位置共用101游标和执行身份");
        Push(timeline, 105, Actor(999));
        Check(timeline.Current.ItemThrow.StartFrame == 101 && timeline.PlaybackFrame == 101,
            "重复确认不改投掷身份或重置游标");

        var stages = Timeline();
        var hold = Throw(ItemThrowPhase.Hold, 101, 121, 0, 0);
        var release = Throw(ItemThrowPhase.Release, 101, 122, 131, 184);
        Push(stages, 119, Actor(119, throwing: prepare)); Push(stages, 120, Actor(120, throwing: prepare));
        Push(stages, 121, Actor(121, throwing: hold)); Push(stages, 122, Actor(122, throwing: release));
        Push(stages, 123, Actor(123, throwing: release)); Push(stages, 124, Actor(124, throwing: release));
        stages.Advance(2f / 64);
        Check(stages.Current.ItemThrow.Phase == ItemThrowPhase.Hold && stages.Current.ItemThrow.PhaseStartFrame == 121,
            "准备结束后保持原执行身份进入持物瞄准");
        stages.Advance(1f / 64);
        Check(stages.Current.ItemThrow.Phase == ItemThrowPhase.Release && !stages.Current.ItemThrow.Released
            && stages.Current.ItemThrow.ReleaseFrame == 131, "开始释放动作不会立即丢掉手持物品");

        var released = Throw(ItemThrowPhase.Release, 101, 122, 131, 184, true);
        var handoff = Timeline();
        Push(handoff, 129, Actor(129, throwing: release)); Push(handoff, 130, Actor(130, throwing: release));
        Push(handoff, 131, Actor(131, throwing: released)); Push(handoff, 132, Actor(132, throwing: released));
        Push(handoff, 133, Actor(133, damage: 133)); Push(handoff, 134, Actor(134, damage: 133));
        handoff.Advance(1f / 64);
        Check(!handoff.Current.ItemThrow.Released && handoff.PlaybackFrame == 130, "真实离手帧前保持手持所有权");
        handoff.Advance(1f / 64);
        Check(handoff.Current.ItemThrow.Released && handoff.Current.ItemThrow.ItemKey == "bomb"
            && handoff.PlaybackFrame == 131, "131游标切换离手状态且保留动作物品定义");
        Push(handoff, 135, Actor(135, damage: 133)); handoff.Advance(2f / 64);
        Check(handoff.Current.ItemThrow.Phase == ItemThrowPhase.None && handoff.Current.LastDamageFrame == 133,
            "受击取消投掷与身体位置在同一游标生效");
        var restored = Timeline();
        Push(restored, 140, Actor(140, throwing: released));
        Check(restored.Current.ItemThrow.Phase == ItemThrowPhase.Release && restored.Current.ItemThrow.Released
            && restored.Current.ItemThrow.PhaseStartFrame == 122,
            "全量恢复从当前释放相位继续，不从准备重播或重建手持物品");
        var gaps = Timeline();
        var gapRelease = Throw(ItemThrowPhase.Release, 101, 102, 111, 164);
        Push(gaps, 100, Actor(100)); Push(gaps, 104, Actor(104, throwing: gapRelease)); Push(gaps, 106, Actor(106, throwing: gapRelease));
        gaps.Advance(4f / 64);
        Check(gaps.PlaybackFrame == 104 && gaps.Current.ItemThrow.PhaseStartFrame == 102,
            "缺帧补入仍用原阶段起点计算动作相位");
    }

    private static void CheckThrowOwnership()
    {
        var timeline = Timeline();
        Push(timeline, 110, Actor(110, throwing: Throw(ItemThrowPhase.Prepare, 101, 101, 0, 121)));
        Check(timeline.Current.ItemThrow.ItemId == 2 && timeline.Current.ItemThrow.Phase == ItemThrowPhase.Prepare,
            "角色投掷状态直接读取库存快照，不依赖投掷物或VFX扫描");
        var released = Timeline();
        Push(released, 140, Actor(140, throwing: Throw(ItemThrowPhase.Release, 101, 122, 131, 184, true)));
        Check(released.Current.ItemThrow.Released && released.Current.ItemThrow.ItemKey == "bomb",
            "物品离开库存后，快照仍保留释放动作的定义与身份");
        var empty = Timeline(); Push(empty, 150, Actor(150));
        Check(empty.Current.ItemThrow.Phase == ItemThrowPhase.None, "无投掷阶段不制造身体动作");
    }

    private static ActorViewTimeline Timeline() => new ActorViewTimeline(64, Fix64.FromInt(100));

    private static void Push(ActorViewTimeline timeline, long frame, ActorSnapshot actor)
        => timeline.Push(frame, actor, ConfirmedInventory.Read(
            Array.Find(actor.Components, component => component.Type == nameof(InventoryComp)).Data, items));

    private static void CheckConfirmedInventory()
    {
        using var root = new ClientRoot();
        root.CreateWorld(new Dictionary<string, ActorConfig>(), items: items);
        var use = new ItemUseState(1, 101, 110, 0, 0, 0);
        var first = new WorldSnapshot { Frame = 105, TickRate = 64, Actors = new[] { Actor(105, use) } };
        root.Views.RecordConfirmed(first);
        ConfirmedInventory inventory = root.Views.GetConfirmedInventory(first, 7);
        Check(inventory.Supply.Item.DisplayName == "supply" && inventory.Supply.Kind == SupplyKind.Stamina
            && inventory.Use.ItemId == 1, "确认库存缓存向同帧消费者提供栏位定义及补给动作");

        var released = Throw(ItemThrowPhase.Release, 101, 122, 131, 184, true);
        var next = new WorldSnapshot { Frame = 131, TickRate = 64, Actors = new[] { Actor(131, throwing: released) } };
        root.Views.RecordConfirmed(next);
        inventory = root.Views.GetConfirmedInventory(next, 7);
        Check(inventory.Throw.Released && inventory.Throw.ItemKey == "bomb" && inventory.Throwable.Item == null
            && root.Views.GetConfirmedInventory(first, 7).Use.ItemId == 0,
            "确认库存跨帧清理旧数据，投出时栏位清空但保留动作");

        root.Views.ResetTimeline();
        Check(root.Views.GetConfirmedInventory(next, 7).Throw.Phase == ItemThrowPhase.None,
            "完整恢复清理确认库存");
    }

    private static ActorSnapshot Actor(int position, ItemUseState use = default, long damage = 0, ItemThrowState throwing = default)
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
            if (throwing.Phase != ItemThrowPhase.None)
            {
                if (!throwing.Released)
                    typeof(InventoryComp).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(inventory, new object[] { items.Create(throwing.ItemId, "bomb") });
                typeof(InventoryComp).GetProperty("Throw").SetValue(inventory, throwing);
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

    private static ItemThrowState Throw(ItemThrowPhase phase, long start, long phaseStart, long release, long end, bool released = false)
        => (ItemThrowState)Activator.CreateInstance(typeof(ItemThrowState), BindingFlags.Instance | BindingFlags.NonPublic,
            null, new object[] { phase, 2L, "bomb", start, phaseStart, release, end,
                new FixVector3(Fix64.Zero, Fix64.Zero, Fix64.One), released, 0L, 0L, 0L, 0L }, null);

    private static void Check(bool pass, string description)
    {
        if (!pass) throw new InvalidOperationException(description);
        checks.Add(description);
        Console.WriteLine("PASS " + description);
    }
}
}
