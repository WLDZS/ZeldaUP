namespace Zelda.Protocol
{
    /// <summary>加入成功后返回服务器分配的玩家编号。</summary>
    public readonly struct JoinResponse
    {
        public long PlayerId { get; }

        public JoinResponse(long playerId)
        {
            PlayerId = playerId;
        }
    }
}
