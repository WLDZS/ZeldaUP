#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using kcp2k;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

/// <summary>编辑器专用的 UDP 双向延迟，只补足自然 RTT 与目标下限的差额。</summary>
public sealed class WeakNetworkKcpClient : KcpClient
{
    // 弱网配置与持久化
    public const int MaximumRttMilliseconds = 5000;
    private static readonly string PreferenceKey = "Zelda.WeakNetwork.MinimumRtt." + Application.dataPath;
    [NoAutoStaticsCleanup]
    private static int minimumRttMilliseconds = Mathf.Clamp(EditorPrefs.GetInt(PreferenceKey, 0), 0, MaximumRttMilliseconds);

    /// <summary>实测 RTT 下限；差额分配到两个方向，0 关闭，初测前保守按零自然延迟估计。</summary>
    public static int MinimumRttMilliseconds
    {
        get => minimumRttMilliseconds;
        set
        {
            minimumRttMilliseconds = Mathf.Clamp(value, 0, MaximumRttMilliseconds);
            EditorPrefs.SetInt(PreferenceKey, minimumRttMilliseconds);
        }
    }

    // 双向延迟队列
    private readonly Queue<(double Due, byte[] Data)> incoming = new();
    private readonly Queue<(double Due, double QueuedAt, byte[] Data)> outgoing = new();

    // 自然 RTT 测量与延迟计算
    private readonly Dictionary<uint, double> pingDelays = new();
    private double naturalRttSeconds;
    private uint lastMeasuredPing;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    private double OneWayDelay => Math.Max(0, MinimumRttMilliseconds / 1000.0 - naturalRttSeconds) * .5;

    public WeakNetworkKcpClient(Action OnConnected, Action<ArraySegment<byte>, KcpChannel> OnData,
        Action OnDisconnected, Action<ErrorCode, string> OnError, KcpConfig config)
        : base(OnConnected, OnData, OnDisconnected, OnError, config) { }

    protected override void RawSend(ArraySegment<byte> data)
    {
        if (socket == null) return;
        double now = Now;
        if (MinimumRttMilliseconds == 0 && outgoing.Count == 0)
        {
            RecordPingDelays(data, 0);
            base.RawSend(data);
        }
        else
            outgoing.Enqueue((now + OneWayDelay, now, Copy(data)));
    }

    protected override bool RawReceive(out ArraySegment<byte> segment)
    {
        if (MinimumRttMilliseconds == 0 && incoming.Count == 0)
        {
            bool received = base.RawReceive(out segment);
            if (received) IncomingDue(segment, Now);
            return received;
        }

        // 基类收包缓冲会在下一次接收时覆盖，延迟交付前必须保留独立副本。
        while (base.RawReceive(out ArraySegment<byte> data))
        {
            double now = Now;
            incoming.Enqueue((IncomingDue(data, now), Copy(data)));
        }

        if (incoming.Count > 0 && (MinimumRttMilliseconds == 0 || incoming.Peek().Due <= Now))
        {
            segment = new ArraySegment<byte>(incoming.Dequeue().Data);
            return true;
        }
        segment = default;
        return false;
    }

    public override void TickOutgoing()
    {
        FlushOutgoing();
        base.TickOutgoing();
        FlushOutgoing();
    }

    protected override void OnDisconnected()
    {
        // 基类在通知后立即关闭 socket；提前发出队列末尾的断线报文，再释放收包副本。
        FlushOutgoing(force: true);
        incoming.Clear();
        pingDelays.Clear();
        naturalRttSeconds = 0;
        lastMeasuredPing = 0;
        base.OnDisconnected();
    }

    private void FlushOutgoing(bool force = false)
    {
        // FIFO 让调低延迟后的新包仍排在旧包后面；设为 0 时立即释放全部待发包。
        while (outgoing.Count > 0 && (force || MinimumRttMilliseconds == 0 || outgoing.Peek().Due <= Now))
        {
            var packet = outgoing.Dequeue();
            var data = new ArraySegment<byte>(packet.Data);
            RecordPingDelays(data, Now - packet.QueuedAt);
            base.RawSend(data);
        }
    }

    private void RecordPingDelays(ArraySegment<byte> data, double injectedSeconds)
    {
        foreach (uint timestamp in ControlTimestamps(data, KcpHeaderReliable.Ping))
            // 重传保留第一次注入等待；丢包或远端处理等待仍属于真实网络耗时。
            if (timestamp > lastMeasuredPing) pingDelays.TryAdd(timestamp, injectedSeconds);
    }

    private double IncomingDue(ArraySegment<byte> data, double now)
    {
        double pongDue = now;
        foreach (uint timestamp in ControlTimestamps(data, KcpHeaderReliable.Pong))
        {
            if (time < timestamp) continue;
            double elapsed = (time - timestamp) / 1000.0;
            if (pingDelays.TryGetValue(timestamp, out double injected))
            {
                // 在原始 UDP 到达时测量，尚未经过 incoming；扣掉该 Ping 实际注入的上行等待。
                naturalRttSeconds = Math.Max(0, elapsed - injected);
                lastMeasuredPing = timestamp;
                // Pong 可能被重传；更旧的 Ping 不再成为新测量，未配对旧记录也一并释放。
                var obsolete = new List<uint>();
                foreach (uint pending in pingDelays.Keys)
                    if (pending <= timestamp) obsolete.Add(pending);
                foreach (uint pending in obsolete) pingDelays.Remove(pending);
            }
            // 目标或自然延迟变化时，旧 Ping 的注入量可能不同；Pong 必须实际等到目标下限。
            pongDue = Math.Max(pongDue, now + MinimumRttMilliseconds / 1000.0 - elapsed);
        }
        return Math.Max(pongDue, now + OneWayDelay);
    }

    private static IEnumerable<uint> ControlTimestamps(ArraySegment<byte> data, KcpHeaderReliable header)
    {
        // 一个可靠 UDP 包可携带多个 KCP 段；只识别未分片的五字节 Ping/Pong。
        if (data.Count < METADATA_SIZE_RELIABLE || data.Array[data.Offset] != (byte)KcpChannel.Reliable)
            yield break;
        int end = data.Offset + data.Count;
        for (int offset = data.Offset + METADATA_SIZE_RELIABLE; offset <= end - Kcp.OVERHEAD;)
        {
            Utils.Decode32U(data.Array, offset + 20, out uint length);
            int body = offset + Kcp.OVERHEAD;
            if (length > end - body) yield break;
            if (data.Array[offset + 4] == Kcp.CMD_PUSH && data.Array[offset + 5] == 0
                && length == 5 && data.Array[body] == (byte)header)
            {
                Utils.Decode32U(data.Array, body + 1, out uint timestamp);
                yield return timestamp;
            }
            offset = body + (int)length;
        }
    }

    private static byte[] Copy(ArraySegment<byte> data)
    {
        var bytes = new byte[data.Count];
        Buffer.BlockCopy(data.Array, data.Offset, bytes, 0, data.Count);
        return bytes;
    }
}
#endif
