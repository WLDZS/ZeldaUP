using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zelda.Core;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Events;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.Skills;
using Zelda.Simulation.World;

/// <summary>客户端根持有的表现系统；拥有当前世界的 View、确认时间线和相机目标通知。</summary>
public sealed class ActorViews : SystemBaseProc, IFrameUpdate
{
    // 世界资源与确认进度
    private SimulationWorld world;
    private PrefabCatalog prefabs;
    private readonly SkillCuePlayback cues;
    internal long ConfirmedFrame { get; private set; }
    private WorldSnapshot inventorySnapshot;
    internal long ConfirmedBaseline { get; private set; } = -1;
    internal CueLibrary BattleCueLibrary { get; set; }
    private RagdollWorld ragdolls;
    public override int UpdateOrder => 100;
    public string LastError { get; private set; } = "";

    // 表现对象与确认历史
    private readonly Dictionary<long, (ActorBase Actor, GameObject Instance)> views = new Dictionary<long, (ActorBase, GameObject)>();
    private readonly Dictionary<long, ActorViewTimeline> timelines = new Dictionary<long, ActorViewTimeline>();
    private readonly Dictionary<long, ConfirmedInventory> confirmedInventories = new Dictionary<long, ConfirmedInventory>();
    private readonly HashSet<ActorBase> failedActors = new HashSet<ActorBase>();
    private readonly Dictionary<long, Dictionary<Renderer, bool>> obscuredActors = new Dictionary<long, Dictionary<Renderer, bool>>();

    // 世界事件订阅
    private IDisposable createdSubscription;
    private IDisposable removedSubscription;


    public bool TryGetView(long actorId, out ActorView view)
    {
        view = views.TryGetValue(actorId, out var entry) ? entry.Instance.GetComponent<ActorView>() : null;
        return view != null;
    }

    public ConfirmedInventory GetConfirmedInventory(WorldSnapshot snapshot, long actorId) =>
        ReferenceEquals(snapshot, inventorySnapshot) && confirmedInventories.TryGetValue(actorId, out var inventory)
            ? inventory : default;

    /// <summary>烟雾遮挡统一控制模型和场景标签，退出烟雾时恢复各 Renderer 原有开关。</summary>
    public bool IsObscured(long actorId) => obscuredActors.ContainsKey(actorId);

    public void SetObscured(long actorId, bool obscured)
    {
        if (!obscured)
        {
            if (!obscuredActors.TryGetValue(actorId, out var saved)) return;
            foreach (var renderer in saved)
                if (renderer.Key != null) renderer.Key.forceRenderingOff = renderer.Value;
            obscuredActors.Remove(actorId);
            return;
        }
        if (!views.TryGetValue(actorId, out var view)) return;
        if (!obscuredActors.TryGetValue(actorId, out var renderers))
        {
            renderers = new Dictionary<Renderer, bool>();
            obscuredActors.Add(actorId, renderers);
        }
        // 装备可能在烟雾期间交换；新增 Renderer 同样受遮挡，不泄露持有武器。
        foreach (Renderer renderer in view.Instance.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderers.ContainsKey(renderer)) renderers.Add(renderer, renderer.forceRenderingOff);
            renderer.forceRenderingOff = true;
        }
    }

    public ActorViews(Func<long, IReadOnlyList<SkillCue>> readCues = null)
    {
        cues = new SkillCuePlayback(readCues, FindCueView);
    }

    internal ActorCueView FindCueView(long actorId) => views.TryGetValue(actorId, out var entry)
        ? entry.Instance.GetComponentInChildren<ActorCueView>(true) : null;

    /// <summary>当前远端实际显示的最早整数帧；没有有效远端样本时为 0。</summary>
    public long ReferenceFrame
    {
        get
        {
            long frame = 0;
            foreach (var entry in timelines)
            {
                if (entry.Key == world.LocalActorId) continue;
                long value = entry.Value.ReferenceFrame;
                if (value > 0 && (frame == 0 || value < frame)) frame = value;
            }
            return frame;
        }
    }

    public void BindWorld(SimulationWorld value)
    {
        ClearWorld();
        LastError = "";
        world = value;
        cues.BindWorld(world);
        if (world == null) return;
        ragdolls = new RagdollWorld(world);
        try
        {
            prefabs = ((ClientRoot)Root).Prefabs;
            createdSubscription = world.Events.Subscribe<ActorCreated>(CreateView);
            removedSubscription = world.Events.Subscribe<ActorRemoved>(RemoveView);
        }
        catch (Exception error) { ReportError(error); }
    }

    private void CreateView(ActorCreated message)
    {
        if (world == null || world.IsReplaying || failedActors.Contains(message.Actor)) return;
        GameObject instance = null;
        bool registered = false;
        try
        {
            var prefab = message.Actor.Components.Get<PrefabComp>();
            // 没有表现资源的逻辑 Actor 仍可接受本地输入、参与模拟和快照。
            if (prefab == null) return;
            instance = UnityEngine.Object.Instantiate(prefabs.Get(prefab.PrefabKey));
            views.Add(message.Actor.Id, (message.Actor, instance));
            registered = true;
            instance.name = $"Actor {message.Actor.Id}";
            if (message.Actor.Components.Get<CombatStateComp>() != null && instance.GetComponent<HitFlashView>() == null)
                instance.AddComponent<HitFlashView>();
            timelines.TryGetValue(message.Actor.Id, out var timeline);
            foreach (ActorView view in instance.GetComponentsInChildren<ActorView>(true))
            {
                BindTimeline(view, message.Actor.Id, timeline);
                if (view is RagdollView ragdoll) ragdoll.Bind(ragdolls);
                if (view is ActorCueView cue) cue.Bind(this);
                view.Init(message.Actor);
            }
        }
        catch (Exception error)
        {
            // Init 中途失败也由创建方释放 View 资源并销毁整个实例。
            if (registered) RemoveView(new ActorRemoved(message.Actor.Id));
            else DestroyView(instance);
            failedActors.Add(message.Actor);
            ReportError(error);
        }
    }

    private void RemoveView(ActorRemoved message)
    {
        if (world == null || world.IsReplaying) return;
        cues.RemoveActor(message.ActorId);
        failedActors.RemoveWhere(actor => actor.Id == message.ActorId);
        if (!views.TryGetValue(message.ActorId, out var view)) return;
        views.Remove(message.ActorId);
        obscuredActors.Remove(message.ActorId);
        timelines.Remove(message.ActorId);
        DestroyView(view.Instance);
    }

    /// <summary>只接收已通过同帧校验的历史状态，不从重放后的预测头提取远端表现。</summary>
    public void RecordConfirmed(WorldSnapshot snapshot)
    {
        if (world == null) return;
        confirmedInventories.Clear();
        inventorySnapshot = snapshot;
        if (ConfirmedBaseline < 0) ConfirmedBaseline = snapshot.Frame;
        foreach (ActorSnapshot actor in snapshot.Actors)
            foreach (CompSnapshot component in actor.Components)
            {
                if (component.Type != nameof(InventoryComp)) continue;
                try { confirmedInventories.Add(actor.ActorId, ConfirmedInventory.Read(component.Data, world.Items)); }
                catch (Exception error) { ReportError(error); }
                break;
            }

        try
        {
            ConfirmedFrame = snapshot.Frame;
            cues.RecordConfirmed(snapshot.Frame);
            foreach (ActorSnapshot actorState in snapshot.Actors)
            {
                bool playsHistory = false;
                bool hasCombatState = false;
                for (int i = 0; i < actorState.Components.Length; i++)
                {
                    string type = actorState.Components[i].Type;
                    if (type == nameof(SkillComp))
                    {
                        playsHistory = true;
                        break;
                    }
                    if (type == nameof(CombatStateComp)) hasCombatState = true;
                }
                for (int i = 0; !playsHistory && i < snapshot.Players.Length; i++)
                    playsHistory = snapshot.Players[i].ActorId == actorState.ActorId;
                if (!playsHistory && !hasCombatState) continue;
                if (!timelines.TryGetValue(actorState.ActorId, out var timeline) || (playsHistory && !timeline.PlaysHistory))
                {
                    // 预测重演可能先移除逻辑 Actor，仍在等待协调的 View 也要接收该帧的伤害。
                    var actor = world.Procs.TryGet(actorState.ActorId, out var proc) ? proc as ActorBase : null;
                    if (actor == null && views.TryGetValue(actorState.ActorId, out var pendingView)) actor = pendingView.Actor;
                    if (actor == null) continue;
                    Fix64 maxHealth = actor.Components.Get<CombatStateComp>()?.MaxHealth ?? Fix64.Zero;
                    timeline = new ActorViewTimeline(snapshot.TickRate, maxHealth, playsHistory);
                    timelines[actorState.ActorId] = timeline;
                    if (views.TryGetValue(actorState.ActorId, out var view))
                        foreach (ActorView component in view.Instance.GetComponentsInChildren<ActorView>(true))
                            BindTimeline(component, actorState.ActorId, timeline);
                }
                var state = timeline.Push(snapshot.Frame, actorState, GetConfirmedInventory(snapshot, actorState.ActorId));
                if (state.HasValue && views.TryGetValue(actorState.ActorId, out var confirmedView))
                    foreach (ActorView component in confirmedView.Instance.GetComponentsInChildren<ActorView>(true))
                        if (component is IConfirmedActorView confirmed)
                            confirmed.RecordConfirmed(snapshot.Frame, state.Value);
            }
        }
        catch (Exception error) { ReportError(error); }
    }

    public void Update(TimeSpan elapsed)
    {
        try
        {
            ragdolls?.Update((float)elapsed.TotalSeconds);
            foreach (var timeline in timelines.Values)
                timeline.Advance((float)elapsed.TotalSeconds);
            cues.Update();
        }
        catch (Exception error) { ReportError(error); }
    }

    /// <summary>完整快照恢复采用新基准，不在旧历史与新快照之间插值。</summary>
    public void ResetTimeline()
    {
        confirmedInventories.Clear();
        inventorySnapshot = null;
        ConfirmedBaseline = -1;
        try
        {
            foreach (long id in obscuredActors.Keys.ToArray()) SetObscured(id, false);
            cues.Reset();
            timelines.Clear();
            ConfirmedFrame = 0;
            foreach (var view in views.Values)
                foreach (ActorView component in view.Instance.GetComponentsInChildren<ActorView>(true))
                {
                    BindTimeline(component, view.Actor.Id, null);
                    if (component is IResettableActorView resettable) resettable.ResetPresentation();
                }
        }
        catch (Exception error) { ReportError(error); }
    }

    private void BindTimeline(ActorView view, long actorId, ActorViewTimeline timeline)
    {
        bool local = actorId == world.LocalActorId;
        if (timeline?.PlaysHistory == false) timeline = null;
        view.Timeline = local ? null : timeline;
        if (view is PlayerAnimView animation) animation.ConfirmedReactions = local ? timeline : null;
        if (view is ActorCueView cue) cue.SupplyTimeline = timeline;
    }

    /// <summary>恢复/重放完成后按最终对象集合协调；普通状态回滚保留 Actor、View 和动画播放。</summary>
    public void Reconcile()
    {
        if (world == null || world.IsReplaying) return;
        try
        {
            var actors = world.Actors.ToDictionary(actor => actor.Id);
            failedActors.RemoveWhere(actor => !actors.TryGetValue(actor.Id, out var current) || !ReferenceEquals(actor, current));
            foreach (long id in timelines.Keys.Where(id => !actors.ContainsKey(id)).ToArray())
                timelines.Remove(id);
            foreach (long id in views.Keys.ToArray())
            {
                var view = views[id];
                if (!actors.TryGetValue(id, out ActorBase actor)
                    || actor.Components.Get<PrefabComp>()?.PrefabKey != view.Actor.Components.Get<PrefabComp>()?.PrefabKey
                    || actor.ConfigKey != view.Actor.ConfigKey)
                {
                    RemoveView(new ActorRemoved(id));
                    continue;
                }
                if (ReferenceEquals(view.Actor, actor)) continue;

                try
                {
                    // 历史生命周期确实替换了同编号 Actor，重绑引用并保留表现位置与相机目标。
                    Vector3 position = view.Instance.transform.position;
                    Quaternion rotation = view.Instance.transform.rotation;
                    foreach (ActorView component in view.Instance.GetComponentsInChildren<ActorView>(true)) component.Init(actor);
                    view.Instance.transform.SetPositionAndRotation(position, rotation);
                    views[id] = (actor, view.Instance);
                }
                catch (Exception error)
                {
                    RemoveView(new ActorRemoved(id));
                    failedActors.Add(actor);
                    ReportError(error);
                }
            }
            foreach (ActorBase actor in actors.Values)
                if (!views.ContainsKey(actor.Id)) CreateView(new ActorCreated(actor));
            cues.Reconcile();
        }
        catch (Exception error) { ReportError(error); }
    }

    private void ClearWorld()
    {
        createdSubscription?.Dispose();
        removedSubscription?.Dispose();
        createdSubscription = removedSubscription = null;
        world = null;
        cues.BindWorld(null);
        prefabs = null;
        foreach (var view in views.Values) DestroyView(view.Instance);
        ragdolls?.Dispose();
        ragdolls = null;
        views.Clear();
        obscuredActors.Clear();
        timelines.Clear();
        confirmedInventories.Clear();
        inventorySnapshot = null;
        ConfirmedBaseline = -1;
        ConfirmedFrame = 0;
        failedActors.Clear();
    }

    protected internal override void Destroy() => ClearWorld();

    private void ReportError(Exception error)
    {
        LastError = error.Message;
        Debug.LogException(error);
    }

    private void DestroyView(GameObject view)
    {
        // 退出 Play 时 Unity 可能已先销毁对象，其 View.OnDestroy 已完成资源释放。
        if (view == null) return;
        try
        {
            foreach (ActorView component in view.GetComponentsInChildren<ActorView>(true))
                if (component is IDisposable resource)
                    try { resource.Dispose(); }
                    catch (Exception error) { ReportError(error); }
        }
        catch (Exception error) { ReportError(error); }
        finally
        {
            try
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(view);
                else UnityEngine.Object.DestroyImmediate(view);
            }
            catch (Exception error) { ReportError(error); }
        }
    }
}
