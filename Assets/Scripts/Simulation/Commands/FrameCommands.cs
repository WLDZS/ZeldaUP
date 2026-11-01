using System;
using Zelda.Simulation.Snapshots;

namespace Zelda.Simulation.Commands
{
    /// <summary>先移除 Actor、登记玩家控制关系并创建 Actor，再投递玩家输入并统一模拟。</summary>
    public sealed class FrameCommands
    {
        public long Frame;
        public long[] RemovedActors = Array.Empty<long>();
        public ActorSnapshot[] SpawnedActors = Array.Empty<ActorSnapshot>();
        public PlayerBinding[] JoinedPlayers = Array.Empty<PlayerBinding>();
        public PlayerMove[] Moves = Array.Empty<PlayerMove>();
        public SnapshotHash StateHash;
    }
}
