using System;

namespace Zelda.Networking.Snapshots
{
    /// <summary>Frame 帧末的全部世界 Actor 及玩家控制关系；恢复后从 Frame + 1 开始执行。</summary>
    public sealed class WorldSnapshot
    {
        public long Frame;
        public int TickRate;
        public long LastProcId;
        public ActorSnapshot[] Actors = Array.Empty<ActorSnapshot>();
        public PlayerBinding[] Players = Array.Empty<PlayerBinding>();
        /// <summary>校验结果本身不进入状态哈希。</summary>
        public SnapshotHash StateHash;
    }
}
