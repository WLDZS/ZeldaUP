namespace Zelda.Networking.Snapshots
{
    /// <summary>玩家的控制关系；Actor 的状态单独保存在 Actors 中。</summary>
    public readonly struct PlayerBinding
    {
        public readonly long PlayerId;
        public readonly long ActorId;
        public PlayerBinding(long playerId, long actorId) { PlayerId = playerId; ActorId = actorId; }
    }
}
