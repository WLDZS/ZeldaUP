namespace Zelda.Protocol
{
    /// <summary>输入到达反馈，不代表已采用；ServerFrame 是收到输入时服务端最后完成的帧。</summary>
    public readonly struct InputArrivalFeedback
    {
        public readonly long Sequence;
        public readonly long TargetFrame;
        public readonly long ServerFrame;

        public InputArrivalFeedback(long sequence, long targetFrame, long serverFrame)
        { Sequence = sequence; TargetFrame = targetFrame; ServerFrame = serverFrame; }
    }
}
