namespace Zelda.Protocol
{
    public readonly struct JoinRejected
    {
        public readonly string Reason;
        public JoinRejected(string reason) { Reason = reason; }
    }
}
