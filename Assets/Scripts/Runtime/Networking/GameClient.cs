using Zelda.Simulation.Prediction;
using System;
using System.Collections.Generic;
using UnityEngine;
using kcp2k;
using Zelda.Protocol;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.World;
using Stopwatch = System.Diagnostics.Stopwatch;

/// <summary>KCP 连接、按帧输入上报，以及客户端预测、权威协调和快照恢复的运行适配。</summary>
[DisallowMultipleComponent]
public class GameClient : MonoBehaviour
{
    private const int MaxPendingFrameCount = 64;

    [Header("服务器连接")]
    [SerializeField] private string serverAddress = "47.122.106.128";
    [SerializeField] private int serverPort = 7777;

    private KcpClient client;
    private ActorViews actorViews;
    private Dictionary<string, ActorConfig> actorConfigs;
    private string configHash;
    private readonly Queue<FrameCommands> frames = new Queue<FrameCommands>();
    private readonly List<FrameCommands> frameBatch = new List<FrameCommands>(RootProc.MaxTicksPerUpdate);
    private ClientPrediction prediction;
    private PredictionLeadController predictionLead;
    private bool hasSnapshot;
    private bool snapshotRequested;
    private long inputSequence;
    private double joinRequestSentTime;
    private double joinRoundTripSeconds;

    public long PlayerId { get; private set; }
    public bool IsJoined => hasSnapshot;
    public SimulationWorld World { get; private set; }

    /// <summary>当前本地玩家已经完成 Init 的表现对象；尚未加入或离开后为 null。</summary>
    public PlayerView LocalPlayerView => actorViews?.LocalPlayerView;
    public event Action<PlayerView> LocalPlayerViewChanged;

    /// <summary>相机已更新、预测尚未推进时采集一次设备输入；采集器负责自己的订阅生命周期。</summary>
    public event Action CollectInput;

    public long ConfirmedFrame => prediction?.ConfirmedFrame ?? 0;
    public int PredictionDepth => prediction == null ? 0 : (int)(prediction.PredictedFrame - prediction.ConfirmedFrame);
    public long RollbackCount => prediction?.RollbackCount ?? 0;
    public int LastRollbackDepth => prediction?.LastRollbackDepth ?? 0;
    public bool IsRecovering => snapshotRequested;
    public long SnapshotRequestCount { get; private set; }
    public int TargetPredictionDepth => predictionLead?.TargetPredictionDepth ?? 0;
    public int ArrivalJitterFrames => predictionLead?.JitterFrames ?? 0;
    public long LastInputArrivalLead => predictionLead?.LastArrivalLeadFrames ?? 0;
    public long InputFeedbackCount => predictionLead?.FeedbackCount ?? 0;
    public long LateInputCount => predictionLead?.LateInputCount ?? 0;

    // 调试面板只读取这些统计，不参与协议或模拟状态。
    public string ServerAddress => serverAddress;
    public int ServerPort => serverPort;
    public string ConnectionStatus { get; private set; } = "未连接";
    public string LastError { get; private set; } = "";
    public uint RoundTripMilliseconds => client?.rttInMilliseconds ?? 0;
    public int KcpSendQueue => client?.SendQueueCount ?? 0;
    public int KcpSendBuffer => client?.SendBufferCount ?? 0;
    public int KcpReceiveQueue => client?.ReceiveQueueCount ?? 0;
    public int KcpReceiveBuffer => client?.ReceiveBufferCount ?? 0;
    public int PendingFrameCount => frames.Count;
    public int PeakPendingFrameCount { get; private set; }
    public long LatestReceivedFrame { get; private set; }
    public double LastFrameReceivedTime { get; private set; } = -1;
    public double LongestFrameGapMilliseconds { get; private set; }
    public double SimulationMilliseconds { get; private set; }

    /// <summary>本次连接的同帧状态校验统计；断开后保留，下一次连接时重置。</summary>
    public long HashCheckCount { get; private set; }
    public long LastHashFrame { get; private set; } = -1;
    public SnapshotHash LocalStateHash { get; private set; }
    public SnapshotHash ServerStateHash { get; private set; }
    public long HashMismatchCount { get; private set; }
    public long FirstDesyncFrame { get; private set; } = -1;
    public bool HasDesync => FirstDesyncFrame >= 0;
    public string DesyncLogPath { get; private set; } = "";
    public double ReconciliationMilliseconds { get; private set; }

    // 累计值在同一个 GameClient 生命周期内单调增加，面板取差值计算速率。
    public long ReceivedFrameCount { get; private set; }
    public long SimulatedFrameCount { get; private set; }
    public long SentInputCount { get; private set; }
    public long ReceivedBytes { get; private set; }
    public long SentBytes { get; private set; }

    private void OnEnable()
    {
        ConnectionStatus = "初始化中";
        LastError = "";
        try
        {
            InitializeAndConnect();
        }
        catch (Exception error)
        {
            LastError = $"客户端初始化失败：{error.Message}";
            Debug.LogException(error, this);
            enabled = false;
            ConnectionStatus = "初始化失败";
        }
    }

    private void InitializeAndConnect()
    {
        PeakPendingFrameCount = 0;
        LongestFrameGapMilliseconds = 0;
        LatestReceivedFrame = 0;
        LastFrameReceivedTime = -1;
        HashCheckCount = 0;
        LastHashFrame = -1;
        LocalStateHash = default;
        ServerStateHash = default;
        HashMismatchCount = 0;
        FirstDesyncFrame = -1;
        DesyncLogPath = "";
        ReconciliationMilliseconds = 0;
        SnapshotRequestCount = 0;
        snapshotRequested = false;
        joinRoundTripSeconds = 0;
        var configs = Resources.Load<ConfigCatalog>(ConfigCatalog.ResourceName);
        if (serverPort < 1 || serverPort > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(serverPort));
        actorConfigs = configs.ReadActorConfigs();
        configHash = configs.ComputeFingerprint();
        inputSequence = 0;
        RootProc.Ins.ResetClock(0, networkDriven: true);
#if UNITY_EDITOR
        client = new WeakNetworkKcpClient(
#else
        client = new KcpClient(
#endif
            OnConnected: () =>
            {
                ConnectionStatus = "等待加入";
                joinRequestSentTime = Time.realtimeSinceStartupAsDouble;
                Send(MessageCodec.Encode(new JoinRequest(configHash)));
            },
            OnData: OnData,
            OnDisconnected: () =>
            {
                ConnectionStatus = "已断开";
                ClearWorld();
            },
            OnError: (error, message) =>
            {
                LastError = $"{error}: {message}";
                Debug.LogError($"[网络] {LastError}", this);
            },
            // 默认32个发送段会被弱网启动预测填满，后续输入排队后会错过目标帧。
            config: new KcpConfig(FastResend: 2, SendWindowSize: 128));
        ConnectionStatus = "连接中";
        client.Connect(serverAddress.Trim(), (ushort)serverPort);
    }

    private void OnData(ArraySegment<byte> data, KcpChannel channel)
    {
        if (channel != KcpChannel.Reliable) return;
        ReceivedBytes += data.Count;
        if (MessageCodec.TryDecode(data, out JoinRejected rejected))
        {
            LastError = rejected.Reason;
            Debug.LogError(rejected.Reason, this);
            client.Disconnect();
        }
        else if (MessageCodec.TryDecode(data, out JoinResponse joined))
        {
            // 首个 KCP Ping/Pong 样本可能尚未返回；加入请求与响应已提供一次真实往返测量。
            joinRoundTripSeconds = Math.Max(0, Time.realtimeSinceStartupAsDouble - joinRequestSentTime);
            ClearWorld();
            PlayerId = joined.PlayerId;
            ConnectionStatus = "等待快照";
            World = new SimulationWorld(actorConfigs, PlayerId);
            actorViews = new ActorViews(World, view => LocalPlayerViewChanged?.Invoke(view));
            prediction = new ClientPrediction(World, PlayerId);
            prediction.StateChecked += CheckStateHash;
        }
        else if (MessageCodec.TryDecode(data, out WorldSnapshot snapshot) && World != null)
        {
            if (hasSnapshot && snapshot.Frame < ConfirmedFrame) return;
            bool initial = !hasSnapshot;
            long started = Stopwatch.GetTimestamp();
            long previousSteps = prediction.SimulatedFrameCount;
            long previousPrediction = World.Frame;
            World.IsReplaying = true;
            try
            {
                actorViews.ResetTimeline();
                prediction.RestoreSnapshot(snapshot);
            }
            finally { World.IsReplaying = false; }
            actorViews.Reconcile();
            SimulatedFrameCount += prediction.SimulatedFrameCount - previousSteps;
            ReconciliationMilliseconds += (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (prediction.NeedsSnapshot)
                throw new InvalidOperationException("权威快照恢复后的状态哈希仍不一致，无法继续预测。");
            frames.Clear();
            hasSnapshot = true;
            snapshotRequested = false;
            ConnectionStatus = "已加入";
            LastError = "";
            LatestReceivedFrame = snapshot.Frame;
            LastFrameReceivedTime = Time.realtimeSinceStartupAsDouble;
            if (!initial && snapshot.Frame > previousPrediction)
                predictionLead.EnsureTargetAtLeast(PredictionTimeTicks(LastFrameReceivedTime),
                    BootstrapPredictionFrame(LastFrameReceivedTime));
            ResetPredictionClock(LastFrameReceivedTime);
            Debug.Log($"[{(initial ? "加入" : "恢复")}] 玩家 {PlayerId}，{RootProc.Ins.TickRate} Tick/s，权威第 {snapshot.Frame} 帧，预测第 {World.Frame} 帧，共 {World.Players.Count} 名玩家。", this);
        }
        else if (MessageCodec.TryDecode(data, out InputArrivalFeedback feedback) && hasSnapshot)
        {
            predictionLead.Observe(feedback.Sequence, feedback.TargetFrame, feedback.ServerFrame,
                PredictionTimeTicks(Time.realtimeSinceStartupAsDouble));
        }
        else if (MessageCodec.TryDecode(data, out FrameCommands frame) && hasSnapshot)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (LastFrameReceivedTime >= 0)
                LongestFrameGapMilliseconds = Math.Max(LongestFrameGapMilliseconds, (now - LastFrameReceivedTime) * 1000);
            LastFrameReceivedTime = now;
            LatestReceivedFrame = frame.Frame;
            ReceivedFrameCount++;
            if (snapshotRequested) return;
            if (frames.Count >= MaxPendingFrameCount)
            {
                // 长时间低帧率/后台积压时，用新基准跳过旧队列，避免应用层无限落后。
                frames.Clear();
                RequestSnapshot();
                return;
            }
            frames.Enqueue(frame);
            PeakPendingFrameCount = Math.Max(PeakPendingFrameCount, frames.Count);
        }
        else
        {
            LastError = "收到不符合当前协议或加入流程的消息。";
            Debug.LogError(LastError, this);
            client.Disconnect();
        }
    }

    private void Update()
    {
        SimulationMilliseconds = 0;
        ReconciliationMilliseconds = 0;
        long simulateStart = Stopwatch.GetTimestamp();
        try
        {
            client?.TickIncoming();
            if (!hasSnapshot) return;
            long reconcileStart = Stopwatch.GetTimestamp();
            long previousSteps = prediction.SimulatedFrameCount;
            long previousPrediction = World.Frame;
            World.IsReplaying = true;
            try
            {
                for (int i = 0; i < RootProc.MaxTicksPerUpdate && frames.Count > 0; i++)
                    frameBatch.Add(frames.Dequeue());
                if (frameBatch.Count > 0) prediction.Receive(frameBatch);
                // 只登记首次完成的新帧；历史回放保持现有 TickCount，不重复发布 Tick。
                while (RootProc.Ins.TickCount < World.Frame)
                    RootProc.Ins.ConfirmFrame(RootProc.Ins.TickCount + 1);
            }
            finally
            {
                frameBatch.Clear();
                World.IsReplaying = false;
            }
            actorViews.Reconcile();
            SimulatedFrameCount += prediction.SimulatedFrameCount - previousSteps;
            ReconciliationMilliseconds += (Stopwatch.GetTimestamp() - reconcileStart) * 1000.0 / Stopwatch.Frequency;
            double now = Time.realtimeSinceStartupAsDouble;
            // 权威进度已经越过预测头时建立新时钟基准；普通历史重放不改变本地计时。
            if (World.Frame > previousPrediction)
            {
                predictionLead.EnsureTargetAtLeast(PredictionTimeTicks(now), BootstrapPredictionFrame(now));
                ResetPredictionClock(now);
            }
            if (prediction.NeedsSnapshot || snapshotRequested)
            {
                predictionLead.GetPredictionSteps(RootProc.Ins, PredictionTimeTicks(now),
                    World.Frame, ConfirmedFrame, canPredict: false);
                RequestSnapshot();
                return;
            }
            CollectInput?.Invoke();
            int steps = predictionLead.GetPredictionSteps(RootProc.Ins, PredictionTimeTicks(Time.realtimeSinceStartupAsDouble),
                World.Frame, ConfirmedFrame, canPredict: World.LocalActorId != 0);
            if (World.LocalActorId == 0) return;
            var blackboard = World.GetActor(World.LocalActorId).Components.Get<InputStateComp>();
            previousSteps = prediction.SimulatedFrameCount;
            for (int i = 0; i < steps; i++)
            {
                var input = new PlayerMove(PlayerId, blackboard.LocalMoveX, blackboard.LocalMoveZ, blackboard.LocalRunPressed, blackboard.LocalJumpSequence);
                if (!prediction.Predict(input)) break;
                SendInput(World.Frame, input.MoveX, input.MoveZ, input.RunPressed, input.JumpSequence);
                RootProc.Ins.ConfirmFrame(World.Frame);
            }
            SimulatedFrameCount += prediction.SimulatedFrameCount - previousSteps;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            Debug.LogException(error, this);
            client.Disconnect();
        }
        finally
        {
            actorViews?.Advance(Time.unscaledDeltaTime);
            SimulationMilliseconds = (Stopwatch.GetTimestamp() - simulateStart) * 1000.0 / Stopwatch.Frequency;
        }
    }

    private static long PredictionTimeTicks(double now) => (long)(now * TimeSpan.TicksPerSecond);

    private long BootstrapPredictionFrame(double now)
    {
        double rttSeconds = RoundTripMilliseconds > 0 ? RoundTripMilliseconds / 1000.0
            : joinRoundTripSeconds > 0 ? joinRoundTripSeconds : 0.1;
        return LatestReceivedFrame + (long)Math.Ceiling((Math.Max(0, now - LastFrameReceivedTime) + rttSeconds)
            * RootProc.Ins.TickRate) + PredictionLeadController.SafetyMarginFrames;
    }

    private void ResetPredictionClock(double now)
    {
        long nowTicks = PredictionTimeTicks(now);
        if (predictionLead == null)
        {
            predictionLead = new PredictionLeadController();
            predictionLead.Reset(nowTicks, BootstrapPredictionFrame(now));
        }
        predictionLead.ResetClock(RootProc.Ins, nowTicks, World.Frame, ConfirmedFrame);
    }

    private void LateUpdate()
    {
        // 本帧采样和新预测输入无需等到下一次画面 Update 才交给 KCP。
        client?.TickOutgoing();
    }

    private void RequestSnapshot()
    {
        if (snapshotRequested) return;
        Send(MessageCodec.Encode(new SnapshotRequest()));
        snapshotRequested = true;
        SnapshotRequestCount++;
        ConnectionStatus = "恢复中";
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && hasSnapshot && World.LocalActorId != 0)
            World.GetActor(World.LocalActorId).Components.Get<InputStateComp>().ClearLocalInput();
    }

    private void CheckStateHash(WorldSnapshot snapshot, SnapshotHash expectedHash)
    {
        LocalStateHash = snapshot.StateHash;
        ServerStateHash = expectedHash;
        LastHashFrame = snapshot.Frame;
        HashCheckCount++;
        if (LocalStateHash == expectedHash)
        {
            actorViews.RecordConfirmed(snapshot);
            return;
        }

        HashMismatchCount++;
        if (HasDesync) return;
        FirstDesyncFrame = snapshot.Frame;
        LastError = $"第 {snapshot.Frame} 帧世界状态失步，已记录首次差异。";
        DesyncLogPath = DesyncReport.Write(snapshot, ServerStateHash, LocalStateHash,
            $"{serverAddress}:{serverPort}", PlayerId, this);
    }

    private void SendInput(long frame, Fix64 x, Fix64 z, bool runPressed, long jumpSequence)
    {
        long sequence = ++inputSequence;
        predictionLead.RecordSent(sequence, frame, PredictionTimeTicks(Time.realtimeSinceStartupAsDouble));
        Send(MessageCodec.Encode(new MoveInput(sequence, frame, x, z, runPressed, jumpSequence)));
        SentInputCount++;
    }

    private void Send(byte[] bytes)
    {
        client.Send(new ArraySegment<byte>(bytes), KcpChannel.Reliable);
        SentBytes += bytes.Length;
    }

    private void ClearWorld()
    {
        hasSnapshot = false;
        snapshotRequested = false;
        SimulationMilliseconds = 0;
        frames.Clear();
        frameBatch.Clear();
        try { BaseProcMgr.Ins.Clear(); }
        finally
        {
            actorViews?.Dispose();
            actorViews = null;
        }
        World = null;
        prediction = null;
        predictionLead = null;
        PlayerId = 0;
        RootProc.Ins.ResetClock(0, networkDriven: true);
    }

    private void OnDisable()
    {
        client?.Disconnect();
        client = null;
        ClearWorld();
        ConnectionStatus = "已停止";
    }
}
