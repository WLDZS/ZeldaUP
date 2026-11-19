using UnityEngine;
using Zelda.Core;

/// <summary>客户端运行上下文，集中创建平台系统并连接输入与本地玩家通知。</summary>
public sealed class ClientRoot : RootProc
{
    public InputProc Input { get; }
    public CameraProc Camera { get; }
    public ClientProc Client { get; }
    public ActorViews Views { get; }
    public BattlePresentation Battle { get; }
    private PrefabCatalog prefabs;

    internal PrefabCatalog Prefabs
    {
        get => prefabs != null ? prefabs : prefabs = Resources.Load<PrefabCatalog>(PrefabCatalog.ResourceName);
        set => prefabs = value;
    }

    public ClientRoot()
    {
        Input = Add(new InputProc());
        Camera = Add(new CameraProc(Input));
        Client = Add(new ClientProc());
        Views = Add(new ActorViews(Client.GetPresentationCues));
        Battle = Add(new BattlePresentation(Client, Input, Views));
        Client.CollectInput += () =>
        {
            Battle.RefreshControlGate();
            return Input.CollectMoveInput(Camera.MovementForward, Camera.AimForward);
        };
        Client.CollectViewFrame += () => Views.ReferenceFrame;
        Client.LocalActorChanged += actor => Input.BindPlayer(actor, Client.PlayerId);
        WorldChanged += Views.BindWorld;
        WorldChanged += Battle.BindWorld;
        Client.SnapshotRestoring += Views.ResetTimeline;
        Client.SnapshotRestoring += Battle.Reset;
        Client.SimulationReconciled += Views.Reconcile;
        Client.StateConfirmed += Views.RecordConfirmed;
        Client.StateConfirmed += Battle.RecordConfirmed;
        Game.CompleteInitialization();
    }
}
