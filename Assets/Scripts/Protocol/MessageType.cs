namespace Zelda.Protocol
{
    public enum MessageType : byte
    {
        JoinRequest = 1,
        JoinResponse = 2,
        MoveInput = 3,
        FrameCommands = 4,
        WorldSnapshot = 5,
        JoinRejected = 6,
        SnapshotRequest = 7,
        InputArrivalFeedback = 8
    }
}
