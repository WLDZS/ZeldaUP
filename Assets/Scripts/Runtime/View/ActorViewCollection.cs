using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Events;
using Zelda.Simulation.World;

/// <summary>拥有一个世界的 Actor 表现实例、事件订阅与本地玩家绑定。</summary>
public sealed class ActorViewCollection : IDisposable
{
    private readonly SimulationWorld world;
    private readonly PrefabCatalog prefabs;
    private readonly Action<PlayerViewMono> localPlayerViewChanged;
    private readonly Dictionary<long, (ActorBase Actor, GameObject Instance)> views = new Dictionary<long, (ActorBase, GameObject)>();
    private readonly IDisposable createdSubscription;
    private readonly IDisposable removedSubscription;

    public PlayerViewMono LocalPlayerView { get; private set; }

    public ActorViewCollection(SimulationWorld world, Action<PlayerViewMono> localPlayerViewChanged)
    {
        this.world = world;
        this.localPlayerViewChanged = localPlayerViewChanged;
        prefabs = Resources.Load<PrefabCatalog>(PrefabCatalog.ResourceName);
        createdSubscription = world.Events.Subscribe<ActorCreated>(CreateView);
        removedSubscription = world.Events.Subscribe<ActorRemoved>(RemoveView);
    }

    private void CreateView(ActorCreated message)
    {
        if (world.IsReplaying) return;
        var prefab = message.Actor.Components.Get<PrefabComp>();
        // 没有表现资源的逻辑 Actor 仍参与世界模拟和快照。
        if (prefab == null) return;
        GameObject instance = UnityEngine.Object.Instantiate(prefabs.Get(prefab.PrefabKey));
        bool registered = false;
        try
        {
            views.Add(message.Actor.Id, (message.Actor, instance));
            registered = true;
            instance.name = $"Actor {message.Actor.Id}";
            foreach (ViewMono view in instance.GetComponentsInChildren<ViewMono>(true)) view.Init(message.Actor);
            if (message.Actor.Id == world.LocalActorId) SetLocalPlayerView(instance.GetComponent<PlayerViewMono>());
        }
        catch
        {
            // Init 中途失败也由创建方释放 View 资源并销毁整个实例。
            if (registered) RemoveView(new ActorRemoved(message.Actor.Id));
            else DestroyView(instance);
            throw;
        }
    }

    private void SetLocalPlayerView(PlayerViewMono view)
    {
        LocalPlayerView = view;
        localPlayerViewChanged(view);
    }

    private void RemoveView(ActorRemoved message)
    {
        if (world.IsReplaying) return;
        if (!views.TryGetValue(message.ActorId, out var view)) return;
        views.Remove(message.ActorId);
        try
        {
            if (LocalPlayerView != null && LocalPlayerView.Actor.Id == message.ActorId) SetLocalPlayerView(null);
        }
        finally { DestroyView(view.Instance); }
    }

    /// <summary>恢复/重放完成后按最终对象集合协调；普通状态回滚保留 Actor、View 和动画播放。</summary>
    public void Reconcile()
    {
        if (world.IsReplaying) return;
        var actors = world.Actors.ToDictionary(actor => actor.Id);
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

            // 历史生命周期确实替换了同编号 Actor，重绑缓存引用；沿用已有的表现位置与相机目标。
            Vector3 position = view.Instance.transform.position;
            Quaternion rotation = view.Instance.transform.rotation;
            foreach (ViewMono component in view.Instance.GetComponentsInChildren<ViewMono>(true)) component.Init(actor);
            view.Instance.transform.SetPositionAndRotation(position, rotation);
            views[id] = (actor, view.Instance);
            if (id == world.LocalActorId) SetLocalPlayerView(view.Instance.GetComponent<PlayerViewMono>());
        }
        foreach (ActorBase actor in actors.Values)
            if (!views.ContainsKey(actor.Id)) CreateView(new ActorCreated(actor));
    }

    public void Dispose()
    {
        createdSubscription.Dispose();
        removedSubscription.Dispose();
        try
        {
            if (LocalPlayerView != null) SetLocalPlayerView(null);
        }
        finally
        {
            foreach (var view in views.Values) DestroyView(view.Instance);
            views.Clear();
        }
    }

    private static void DestroyView(GameObject view)
    {
        // 退出 Play 时 Unity 可能已先销毁对象，其 View.OnDestroy 已完成资源释放。
        if (view == null) return;
        try
        {
            foreach (ViewMono component in view.GetComponentsInChildren<ViewMono>(true))
                if (component is IDisposable resource) resource.Dispose();
        }
        finally
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(view);
            else UnityEngine.Object.DestroyImmediate(view);
        }
    }
}
