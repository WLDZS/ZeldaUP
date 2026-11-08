using Zelda.Core;

/// <summary>客户端运行上下文，集中创建平台系统并连接输入与本地玩家通知。</summary>
public sealed class ClientRoot : RootProc
{
    public InputProc Input { get; }
    public CameraProc Camera { get; }
    public ClientProc Client { get; }
    public ActorViews Views { get; }

    public ClientRoot()
    {
        Input = Add(new InputProc());
        Camera = Add(new CameraProc(Input));
        Client = Add(new ClientProc());
        Views = Add(new ActorViews(Client.GetPredictedSnapshot, Client.GetPresentationCues));
        Client.CollectInput += () => Input.CollectMoveInput(Camera.MovementForward);
        Client.CollectViewFrame += () => Views.ReferenceFrame;
        Client.LocalActorChanged += actor => Input.BindPlayer(actor, Client.PlayerId);
        WorldChanged += Views.BindWorld;
        Client.SnapshotRestoring += Views.ResetTimeline;
        Client.SimulationReconciled += Views.Reconcile;
        Client.StateConfirmed += Views.RecordConfirmed;
        Game.CompleteInitialization();
    }
}
