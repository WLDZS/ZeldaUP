using Zelda.Simulation.Snapshots;

/// <summary>接收已通过同帧校验的 Actor 快照，维护各自的确认表现历史。</summary>
public interface IConfirmedActorView
{
    void RecordConfirmed(long frame, ActorSnapshot snapshot);
}
