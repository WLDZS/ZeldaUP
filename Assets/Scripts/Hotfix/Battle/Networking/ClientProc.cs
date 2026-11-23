using Zelda.Core;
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
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.Skills;
using Zelda.Simulation.World;
using Zelda.Simulation.Physics;
using Zelda.Simulation.Items;
using Stopwatch = System.Diagnostics.Stopwatch;

/// <summary>KCP 连接、按帧输入上报，以及客户端预测、权威协调和快照恢复的运行适配。</summary>
public sealed class ClientProc : SystemBaseProc, IFrameUpdate, ILateFrameUpdate
{
    private const int MaxPendingFrameCount = 64;

    // 连接配置与日志上下文
    private UnityEngine.Object context;
    public override int UpdateOrder => 0;
    internal ClientNetworkMetrics Metrics { get; } = new ClientNetworkMetrics();
    public string LastError { get; private set; } = "";
    public long ConfirmedFrame => prediction?.ConfirmedFrame ?? 0;

    // 连接与入口提供的世界配置
    internal string ServerAddress { get; private set; } = "";
    internal int ServerPort { get; private set; }
    private KcpClient client;
    private IReadOnlyDictionary<string, ActorConfig> actorConfigs;
    private SkillLibrary skills;
    private PhysicsConfigLibrary physicsConfigs;
    private ItemLibrary items;
    private JoinRequest? pendingJoinRequest;

    // 权威帧队列
    internal long LatestReceivedFrame { get; private set; }
    internal double LastFrameReceivedTime { get; private set; } = -1;
    private readonly Queue<FrameCommands> frames = new Queue<FrameCommands>();
    private readonly List<FrameCommands> frameBatch = new List<FrameCommands>(MaxPendingFrameCount);

    // 预测与恢复状态
    private ClientPrediction prediction;
    private PredictionLeadController predictionLead;
    private bool hasSnapshot;
    private bool snapshotRequested;
    private bool battleLoadedReported;

    // 输入序号与握手计时
    private long inputSequence;
    private double joinRequestSentTime;
    private double joinRoundTripSeconds;

    // 当前会话与模拟上下文
    public long PlayerId { get; private set; }
    public bool IsJoined => hasSnapshot;
    public BattleStatus? CurrentBattleStatus { get; private set; }
    /// <summary>最近一次通过同帧哈希校验的状态；战局、结算与观战只读取这个确认边界。</summary>
    public WorldSnapshot ConfirmedSnapshot { get; private set; }
    public SimulationWorld World => Root.World;

    // 逻辑世界通知与本地玩家绑定；不依赖场景表现是否创建成功。
    private ActorBase localActor;
    public event Action SnapshotRestoring;
    public event Action SimulationReconciled;
    public event Action<WorldSnapshot> StateConfirmed;
    public event Action<ActorBase> LocalActorChanged;

    /// <summary>相机已更新、预测尚未推进时向本地输入源取一条操作命令。</summary>
    public event Func<PlayerMove?> CollectInput;

    /// <summary>与操作命令一起采集远端角色实际播放的整数帧，0 表示没有观察参考。</summary>
    public event Func<long> CollectViewFrame;

    internal IReadOnlyList<SkillCue> GetPresentationCues(long frame) => prediction?.GetCues(frame);

    internal uint RoundTripMilliseconds => client?.rttInMilliseconds ?? 0;
    internal int KcpSendQueue => client?.SendQueueCount ?? 0;
    internal int KcpSendBuffer => client?.SendBufferCount ?? 0;
    internal int KcpReceiveQueue => client?.ReceiveQueueCount ?? 0;
    internal int KcpReceiveBuffer => client?.ReceiveBufferCount ?? 0;
    internal int PendingFrameCount => frames.Count;
    internal bool IsRecovering => snapshotRequested;
    internal int PredictionDepth => prediction == null ? 0 : (int)(prediction.PredictedFrame - prediction.ConfirmedFrame);
    internal long RollbackCount => prediction?.RollbackCount ?? 0;
    internal int LastRollbackDepth => prediction?.LastRollbackDepth ?? 0;
    internal PredictionLeadController PredictionLead => predictionLead;

    public bool Connect(string address, int port, IReadOnlyDictionary<string, ActorConfig> actorConfigs,
        SkillLibrary skills, string configHash, UnityEngine.Object context, PhysicsConfigLibrary physicsConfigs = null,
        ItemLibrary items = null, JoinRequest? joinRequest = null)
    {
        ServerAddress = address;
        ServerPort = port;
        this.actorConfigs = actorConfigs;
        this.skills = skills;
        this.physicsConfigs = physicsConfigs;
        this.items = items;
        pendingJoinRequest = joinRequest ?? new JoinRequest(configHash);
        this.context = context;
        Metrics.ConnectionStatus = "初始化中";
        LastError = "";
        try
        {
            Root.Game.BeginLoading();
            InitializeAndConnect();
            return true;
        }
        catch (Exception error)
        {
            ReportInitializationFailure(address, port, error, context);
            return false;
        }
    }

    /// <summary>配置准备或连接初始化失败时，清理会话并保留诊断信息。</summary>
    internal void ReportInitializationFailure(string address, int port, Exception error, UnityEngine.Object context)
    {
        ServerAddress = address;
        ServerPort = port;
        LastError = $"客户端初始化失败：{error.Message}";
        Debug.LogException(error, context);
        Disconnect();
        Metrics.ConnectionStatus = "初始化失败";
    }

    private void InitializeAndConnect()
    {
        Metrics.Reset();
        LatestReceivedFrame = 0;
        LastFrameReceivedTime = -1;
        snapshotRequested = false;
        joinRoundTripSeconds = 0;
        if (ServerPort < 1 || ServerPort > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(ServerPort));
        inputSequence = 0;
        Root.ResetClock(0, networkDriven: true);
#if UNITY_EDITOR
        client = new WeakNetworkKcpClient(
#else
        client = new KcpClient(
#endif
            OnConnected: () =>
            {
                Metrics.ConnectionStatus = "等待加入";
                joinRequestSentTime = Time.realtimeSinceStartupAsDouble;
                try { Send(MessageCodec.Encode(pendingJoinRequest.Value)); }
                finally { pendingJoinRequest = null; }
            },
            OnData: OnData,
            OnDisconnected: () =>
            {
                pendingJoinRequest = null;
                Metrics.ConnectionStatus = "已断开";
                Root.Game.ExitGame(ClearWorld);
            },
            OnError: (error, message) =>
            {
                LastError = $"{error}: {message}";
                Debug.LogError($"[网络] {LastError}", context);
            },
            // 默认32个发送段会被弱网启动预测填满，后续输入排队后会错过目标帧。
            config: new KcpConfig(FastResend: 2, SendWindowSize: 128));
        Metrics.ConnectionStatus = "连接中";
        client.Connect(ServerAddress.Trim(), (ushort)ServerPort);
    }

    private void OnData(ArraySegment<byte> data, KcpChannel channel)
    {
        if (channel != KcpChannel.Reliable) return;
        Metrics.ReceivedBytes += data.Count;
        if (MessageCodec.TryDecode(data, out JoinRejected rejected))
        {
            LastError = rejected.Reason;
            Debug.LogError(rejected.Reason, context);
            client.Disconnect();
        }
        else if (MessageCodec.TryDecode(data, out JoinResponse joined))
        {
            // 首个 KCP Ping/Pong 样本可能尚未返回；加入请求与响应已提供一次真实往返测量。
            joinRoundTripSeconds = Math.Max(0, Time.realtimeSinceStartupAsDouble - joinRequestSentTime);
            ClearWorld();
            PlayerId = joined.PlayerId;
            Metrics.ConnectionStatus = "等待快照";
            Root.CreateWorld(actorConfigs, PlayerId, skills, physicsConfigs, items);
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
                ConfirmedSnapshot = null;
                SnapshotRestoring?.Invoke();
                prediction.RestoreSnapshot(snapshot);
            }
            finally { World.IsReplaying = false; }
            UpdateLocalActor();
            SimulationReconciled?.Invoke();
            Metrics.SimulatedFrameCount += prediction.SimulatedFrameCount - previousSteps;
            Metrics.ReconciliationMilliseconds += (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (prediction.NeedsSnapshot)
                throw new InvalidOperationException("权威快照恢复后的状态哈希仍不一致，无法继续预测。");
            frames.Clear();
            hasSnapshot = true;
            snapshotRequested = false;
            Metrics.ConnectionStatus = "已加入";
            LastError = "";
            LatestReceivedFrame = snapshot.Frame;
            LastFrameReceivedTime = Time.realtimeSinceStartupAsDouble;
            if (!initial && snapshot.Frame > previousPrediction)
                predictionLead.EnsureTargetAtLeast(PredictionTimeTicks(LastFrameReceivedTime),
                    BootstrapPredictionFrame(LastFrameReceivedTime));
            ResetPredictionClock(LastFrameReceivedTime);
            if (initial)
            {
                Root.Game.EnterGame();
                if (IsDestroyed || !hasSnapshot) return;
            }
            Debug.Log($"[{(initial ? "加入" : "恢复")}] 玩家 {PlayerId}，{Root.TickRate} Tick/s，权威第 {snapshot.Frame} 帧，预测第 {World.Frame} 帧，共 {World.Players.Count} 名玩家。", context);
        }
        else if (MessageCodec.TryDecode(data, out InputArrivalFeedback feedback) && hasSnapshot)
        {
            predictionLead.Observe(feedback.Sequence, feedback.TargetFrame, feedback.ServerFrame, feedback.SentAtTicks,
                PredictionTimeTicks(Time.realtimeSinceStartupAsDouble));
        }
        else if (MessageCodec.TryDecode(data, out BattleStatus status) && PlayerId != 0)
        {
            CurrentBattleStatus = status;
        }
        else if (MessageCodec.TryDecode(data, out FrameCommands frame) && hasSnapshot)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (LastFrameReceivedTime >= 0)
                Metrics.LongestFrameGapMilliseconds = Math.Max(Metrics.LongestFrameGapMilliseconds, (now - LastFrameReceivedTime) * 1000);
            LastFrameReceivedTime = now;
            LatestReceivedFrame = frame.Frame;
            Metrics.ReceivedFrameCount++;
            if (snapshotRequested) return;
            if (frames.Count >= MaxPendingFrameCount)
            {
                // 长时间低帧率/后台积压时，用新基准跳过旧队列，避免应用层无限落后。
                frames.Clear();
                RequestSnapshot();
                return;
            }
            frames.Enqueue(frame);
            Metrics.PeakPendingFrameCount = Math.Max(Metrics.PeakPendingFrameCount, frames.Count);
        }
        else
        {
            LastError = "收到不符合当前协议或加入流程的消息。";
            Debug.LogError(LastError, context);
            client.Disconnect();
        }
    }

    public void Update(TimeSpan elapsed)
    {
        Metrics.SimulationMilliseconds = 0;
        Metrics.ReconciliationMilliseconds = 0;
        long simulateStart = Stopwatch.GetTimestamp();
        try
        {
            client?.TickIncoming();
            if (!hasSnapshot || !Root.IsRunning) return;
            long reconcileStart = Stopwatch.GetTimestamp();
            long previousSteps = prediction.SimulatedFrameCount;
            long previousPrediction = World.Frame;
            World.IsReplaying = true;
            try
            {
                while (frames.Count > 0)
                    frameBatch.Add(frames.Dequeue());
                if (frameBatch.Count > 0) prediction.Receive(frameBatch);
                // 只登记首次完成的新帧；历史回放保持现有 TickCount，不重复发布 Tick。
                while (Root.TickCount < World.Frame)
                    Root.ConfirmFrame(Root.TickCount + 1);
            }
            finally
            {
                frameBatch.Clear();
                World.IsReplaying = false;
            }
            UpdateLocalActor();
            SimulationReconciled?.Invoke();
            Metrics.SimulatedFrameCount += prediction.SimulatedFrameCount - previousSteps;
            Metrics.ReconciliationMilliseconds += (Stopwatch.GetTimestamp() - reconcileStart) * 1000.0 / Stopwatch.Frequency;
            double now = Time.realtimeSinceStartupAsDouble;
            // 权威进度已经越过预测头时建立新时钟基准；普通历史重放不改变本地计时。
            if (World.Frame > previousPrediction)
            {
                predictionLead.EnsureTargetAtLeast(PredictionTimeTicks(now), BootstrapPredictionFrame(now));
                ResetPredictionClock(now);
            }
            if (prediction.NeedsSnapshot || snapshotRequested)
            {
                predictionLead.GetPredictionSteps(PredictionTimeTicks(now),
                    World.Frame, ConfirmedFrame, canPredict: false);
                RequestSnapshot();
                return;
            }
            PlayerMove? sampledInput = CollectInput?.Invoke();
            long sampledViewFrame = CollectViewFrame?.Invoke() ?? 0;
            int steps = predictionLead.GetPredictionSteps(PredictionTimeTicks(Time.realtimeSinceStartupAsDouble),
                World.Frame, ConfirmedFrame, canPredict: World.LocalActorId != 0);
            if (World.LocalActorId == 0) return;
            var localInput = World.GetActor(World.LocalActorId).Components.Get<InputStateComp>();
            PlayerMove input = sampledInput ?? new PlayerMove(PlayerId, localInput.Input.WithZeroMotion(keepThrowHeld: true));
            previousSteps = prediction.SimulatedFrameCount;
            for (int i = 0; i < steps && World.LocalActorId != 0; i++)
            {
                long targetFrame = World.Frame + 1;
                long viewFrame = sampledViewFrame > 0 && sampledViewFrame <= targetFrame ? sampledViewFrame : 0;
                var priorInput = World.GetActor(World.LocalActorId).Components.Get<InputStateComp>();
                // 同一次攻击保留已固定的偏移，普通移动样本不因播放游标变化而改变模拟输入。
                byte lagTicks = priorInput.LagCompensationTicks;
                if (input.Input.AttackSequence > priorInput.Input.AttackSequence)
                    lagTicks = viewFrame == 0 ? (byte)0
                        : (byte)System.Math.Min(HitSystem.MaxCompensationTicks, targetFrame - viewFrame);
                PlayerMove fixedInput = input.WithLagCompensationTicks(lagTicks);
                if (!prediction.Predict(fixedInput)) break;
                SendInput(World.Frame, viewFrame, fixedInput);
                Root.ConfirmFrame(World.Frame);
            }
            Metrics.SimulatedFrameCount += prediction.SimulatedFrameCount - previousSteps;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            Debug.LogException(error, context);
            client.Disconnect();
        }
        finally
        {
            Metrics.SimulationMilliseconds = (Stopwatch.GetTimestamp() - simulateStart) * 1000.0 / Stopwatch.Frequency;
        }
    }

    private static long PredictionTimeTicks(double now) => (long)(now * TimeSpan.TicksPerSecond);

    private long BootstrapPredictionFrame(double now)
    {
        uint rttMilliseconds = RoundTripMilliseconds;
        double rttSeconds = rttMilliseconds > 0 ? rttMilliseconds / 1000.0
            : joinRoundTripSeconds > 0 ? joinRoundTripSeconds : 0.1;
        return LatestReceivedFrame + (long)Math.Ceiling((Math.Max(0, now - LastFrameReceivedTime) + rttSeconds)
            * Root.TickRate) + PredictionLeadController.SafetyMarginFrames;
    }

    private void ResetPredictionClock(double now)
    {
        long nowTicks = PredictionTimeTicks(now);
        if (predictionLead == null)
        {
            predictionLead = new PredictionLeadController();
            predictionLead.Reset(nowTicks, BootstrapPredictionFrame(now));
        }
        long predictedFrame = World.Frame;
        Root.ResetClock(predictedFrame, networkDriven: true);
        predictionLead.ResetClock(nowTicks, predictedFrame, ConfirmedFrame);
    }

    public void LateUpdate(TimeSpan elapsed)
    {
        // 本帧采样和新预测输入无需等到下一次画面 Update 才交给 KCP。
        client?.TickOutgoing();
    }

    private void RequestSnapshot()
    {
        if (snapshotRequested) return;
        Send(MessageCodec.Encode(new SnapshotRequest()));
        snapshotRequested = true;
        Metrics.SnapshotRequestCount++;
        Metrics.ConnectionStatus = "恢复中";
    }

    private void CheckStateHash(WorldSnapshot snapshot, SnapshotHash expectedHash)
    {
        Metrics.LocalStateHash = snapshot.StateHash;
        Metrics.ServerStateHash = expectedHash;
        Metrics.LastHashFrame = snapshot.Frame;
        Metrics.HashCheckCount++;
        if (snapshot.StateHash == expectedHash)
        {
            ConfirmedSnapshot = snapshot;
            StateConfirmed?.Invoke(snapshot);
            return;
        }

        Metrics.HashMismatchCount++;
        if (Metrics.HasDesync) return;
        Metrics.FirstDesyncFrame = snapshot.Frame;
        LastError = $"第 {snapshot.Frame} 帧世界状态失步，已记录首次差异。";
        Metrics.DesyncLogPath = DesyncReport.Write(snapshot, Metrics.ServerStateHash, Metrics.LocalStateHash,
            $"{ServerAddress}:{ServerPort}", PlayerId, context);
    }

    private void SendInput(long frame, long viewFrame, PlayerMove input)
    {
        long sequence = ++inputSequence;
        long sentAtTicks = PredictionTimeTicks(Time.realtimeSinceStartupAsDouble);
        predictionLead.RecordSent(sequence, frame, sentAtTicks);
        Send(MessageCodec.Encode(new MoveInput(sequence, frame, input.Input, viewFrame, sentAtTicks)));
        Metrics.SentInputCount++;
    }

    /// <summary>场景加载和首快照均已完成后，上报当前连接就绪；同一连接只发送一次。</summary>
    public void ReportBattleLoaded()
    {
        if (!hasSnapshot || battleLoadedReported) return;
        Send(MessageCodec.Encode(new BattleLoaded()));
        battleLoadedReported = true;
    }

    private void Send(byte[] bytes)
    {
        client.Send(new ArraySegment<byte>(bytes), KcpChannel.Reliable);
        Metrics.SentBytes += bytes.Length;
    }

    private void UpdateLocalActor()
    {
        ActorBase actor = World != null && World.LocalActorId != 0 ? World.GetActor(World.LocalActorId) : null;
        if (ReferenceEquals(localActor, actor)) return;
        localActor = actor;
        LocalActorChanged?.Invoke(actor);
    }

    private void ClearWorld()
    {
        hasSnapshot = false;
        snapshotRequested = false;
        battleLoadedReported = false;
        CurrentBattleStatus = null;
        ConfirmedSnapshot = null;
        Metrics.SimulationMilliseconds = 0;
        frames.Clear();
        frameBatch.Clear();
        try
        {
            Root.ClearWorld();
        }
        finally
        {
            prediction = null;
            predictionLead = null;
            PlayerId = 0;
            UpdateLocalActor();
        }
    }

    public void Disconnect()
    {
        pendingJoinRequest = null;
        if (IsDestroyed) return;
        Root.Game.ExitGame(() =>
        {
            var connection = client;
            client = null;
            try { connection?.Disconnect(); }
            finally
            {
                ClearWorld();
                if (connection != null) Metrics.ConnectionStatus = "已停止";
                context = null;
            }
        });
    }

    protected internal override void Destroy() => Disconnect();
}
