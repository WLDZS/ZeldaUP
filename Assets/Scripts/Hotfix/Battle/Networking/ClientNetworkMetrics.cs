using Zelda.Simulation.Snapshots;

/// <summary>连接诊断与累计统计；累计流量和帧数在同一 ClientProc 生命周期内单调增加。</summary>
internal sealed class ClientNetworkMetrics
{
    internal long SnapshotRequestCount;
    internal string ConnectionStatus = "未连接";
    internal int PeakPendingFrameCount;
    internal double LongestFrameGapMilliseconds;
    internal double SimulationMilliseconds;
    internal long HashCheckCount;
    internal long LastHashFrame = -1;
    internal SnapshotHash LocalStateHash;
    internal SnapshotHash ServerStateHash;
    internal long HashMismatchCount;
    internal long FirstDesyncFrame = -1;
    internal string DesyncLogPath = "";
    internal double ReconciliationMilliseconds;
    internal long ReceivedFrameCount;
    internal long SimulatedFrameCount;
    internal long SentInputCount;
    internal long ReceivedBytes;
    internal long SentBytes;

    internal bool HasDesync => FirstDesyncFrame >= 0;

    internal void Reset()
    {
        PeakPendingFrameCount = 0;
        LongestFrameGapMilliseconds = 0;
        HashCheckCount = 0;
        LastHashFrame = -1;
        LocalStateHash = default;
        ServerStateHash = default;
        HashMismatchCount = 0;
        FirstDesyncFrame = -1;
        DesyncLogPath = "";
        ReconciliationMilliseconds = 0;
        SnapshotRequestCount = 0;
    }
}
