namespace Zelda.Protocol
{
    /// <summary>版本与配置必须匹配，才允许进入同一模拟世界。</summary>
    public readonly struct JoinRequest
    {
        public readonly int Version;
        public readonly string ConfigHash;
        public JoinRequest(string configHash, int version = MessageCodec.Version)
        { Version = version; ConfigHash = configHash; }
    }
}
