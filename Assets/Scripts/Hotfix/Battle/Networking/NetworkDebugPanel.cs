using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Zelda.Simulation.Prediction;

/// <summary>原生 OnGUI 联机调试面板，只读取客户端统计；F3 显示或隐藏。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(GameClient))]
[DefaultExecutionOrder(200)]
public sealed class NetworkDebugPanel : MonoBehaviour
{
    // 面板显示配置
    [SerializeField, InspectorName("显示面板")]
    private bool visible = true;
    [SerializeField, InspectorName("左上角位置")]
    private Vector2 position = new Vector2(12f, 12f);
    [SerializeField, Range(0.75f, 2f), InspectorName("界面缩放")]
    private float scale = 1f;

    // 采样周期与显示行
    private const double SampleInterval = 0.5;
    private const float Width = 420f;
    private const float RowHeight = 22f;
    private const float GroupHeight = 28f;
    private static readonly string[] labels =
    {
        "连接", "服务器", "画面", "最慢画面帧", "网络往返 RTT",
        "目标逻辑频率", "收帧 / 模拟", "帧号（收 / 模拟）", "待处理帧",
        "收帧间隔", "客户端更新耗时峰值", "输入上报", "应用流量",
        "KCP 待发 / 待确认", "KCP 待取 / 缓冲",
        "帧校验", "校验帧 / 次数", "权威协调耗时峰值", "本地世界哈希", "服务器世界哈希", "失步帧数",
        "确认帧 / 预测深度", "回滚次数 / 最近深度", "快照恢复请求",
        "目标深度 / 抖动", "到达余量 / 迟到", "反馈样本 / 距今"
    };
    private readonly string[] values = new string[labels.Length];
    private readonly (string Title, int[] Rows, bool Expanded)[] groups =
    {
        ("连接与延迟", new[] { 0, 1, 4 }, true),
        ("时钟与性能", new[] { 2, 3, 5, 10, 17 }, false),
        ("网络收发", new[] { 6, 7, 8, 9, 11, 12, 13, 14 }, false),
        ("预测与回滚", new[] { 21, 24, 25, 26, 22, 23 }, true),
        ("状态校验", new[] { 15, 16, 20, 18, 19 }, false)
    };

    // 客户端与界面缓存
    private ClientProc gameClient;
    private InputProc input;
    private GUIStyle labelStyle;
    private GUIStyle valueStyle;
    private GUIStyle titleStyle;
    private GUIStyle noteStyle;
    private GUIStyle hashStyle;
    private GUIStyle groupStyle;
    private GUILayoutOption labelWidth;
    private Vector2 scrollPosition;
    private string errorText = "";

    // 本轮采样与耗时峰值
    private double sampleStarted;
    private int renderFrames;
    private double maxFrameMilliseconds;
    private double maxSimulationMilliseconds;
    private double maxReconciliationMilliseconds;

    // 速率计算的上一轮计数
    private long previousReceivedFrames;
    private long previousSimulatedFrames;
    private long previousInputs;
    private long previousReceivedBytes;
    private long previousSentBytes;

    private void OnEnable()
    {
        var client = GetComponent<GameClient>();
        gameClient = client.Proc;
        input = client.Root.Input;
        // 样式只创建一次，不在 OnGUI 每次重绘时创建。
        labelStyle = new GUIStyle
        {
            fontSize = 14, alignment = TextAnchor.MiddleLeft, fixedHeight = RowHeight,
            normal = { textColor = new Color(0.72f, 0.76f, 0.82f) }
        };
        valueStyle = new GUIStyle(labelStyle)
        {
            alignment = TextAnchor.MiddleRight, normal = { textColor = Color.white }
        };
        titleStyle = new GUIStyle(labelStyle)
        {
            fontSize = 16, fontStyle = FontStyle.Bold, fixedHeight = 28f,
            normal = { textColor = Color.white }
        };
        noteStyle = new GUIStyle(labelStyle) { fontSize = 12, fixedHeight = 0, wordWrap = true };
        hashStyle = new GUIStyle(valueStyle) { fontSize = 12 };
        groupStyle = new GUIStyle(labelStyle)
        {
            fontStyle = FontStyle.Bold, fixedHeight = GroupHeight,
            padding = new RectOffset(4, 4, 0, 0),
            normal = { textColor = new Color(0.62f, 0.79f, 0.96f) },
            hover = { textColor = Color.white }, active = { textColor = Color.white }
        };
        labelWidth = GUILayout.Width(140f);
        input.PointerOverOverlay = ContainsScreenPoint;
        for (int i = 0; i < values.Length; i++) values[i] = "—";
        sampleStarted = Time.realtimeSinceStartupAsDouble;
        renderFrames = 0;
        maxFrameMilliseconds = 0;
        maxSimulationMilliseconds = 0;
        maxReconciliationMilliseconds = 0;
        SaveCounters();
    }

    private void OnDisable()
    {
        if (input.PointerOverOverlay == ContainsScreenPoint)
            input.PointerOverOverlay = null;
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            visible = !visible;

        renderFrames++;
        maxFrameMilliseconds = Math.Max(maxFrameMilliseconds, Time.unscaledDeltaTime * 1000.0);
        maxSimulationMilliseconds = Math.Max(maxSimulationMilliseconds, gameClient.SimulationMilliseconds);
        maxReconciliationMilliseconds = Math.Max(maxReconciliationMilliseconds, gameClient.ReconciliationMilliseconds);
        double now = Time.realtimeSinceStartupAsDouble;
        double elapsed = now - sampleStarted;
        if (elapsed < SampleInterval) return;

        RefreshValues(now, elapsed);
        sampleStarted = now;
        renderFrames = 0;
        maxFrameMilliseconds = 0;
        maxSimulationMilliseconds = 0;
        maxReconciliationMilliseconds = 0;
        SaveCounters();
    }

    private void RefreshValues(double now, double elapsed)
    {
        double receivedRate = (gameClient.ReceivedFrameCount - previousReceivedFrames) / elapsed;
        double simulatedRate = (gameClient.SimulatedFrameCount - previousSimulatedFrames) / elapsed;
        double inputRate = (gameClient.SentInputCount - previousInputs) / elapsed;
        double receiveKiB = (gameClient.ReceivedBytes - previousReceivedBytes) / elapsed / 1024;
        double sendKiB = (gameClient.SentBytes - previousSentBytes) / elapsed / 1024;
        values[0] = gameClient.ConnectionStatus + (gameClient.IsJoined ? $" · 玩家 {gameClient.PlayerId}" : "")
            + (Application.isFocused ? "" : " · 失焦");
        values[1] = $"{gameClient.ServerAddress}:{gameClient.ServerPort}";
        values[2] = $"{renderFrames / elapsed:F0} FPS / {elapsed * 1000 / renderFrames:F1} ms";
        values[3] = $"{maxFrameMilliseconds:F1} ms";
        values[4] = !gameClient.IsJoined ? "—"
            : gameClient.RoundTripMilliseconds == 0 ? "采样中" : $"{gameClient.RoundTripMilliseconds} ms";
        values[5] = gameClient.IsJoined
            ? $"{gameClient.Root.TickRate} Tick/s / {1000.0 / gameClient.Root.TickRate:F2} ms" : "—";
        values[6] = $"{receivedRate:F1} / {simulatedRate:F1} 帧/s";
        values[7] = gameClient.IsJoined ? $"{gameClient.LatestReceivedFrame} / {gameClient.World.Frame}" : "—";
        values[8] = $"{gameClient.PendingFrameCount} / 峰值 {gameClient.PeakPendingFrameCount}";
        values[9] = gameClient.IsJoined && gameClient.LastFrameReceivedTime >= 0
            ? $"距今 {(now - gameClient.LastFrameReceivedTime) * 1000:F0} / 最长 {gameClient.LongestFrameGapMilliseconds:F0} ms" : "—";
        values[10] = $"{maxSimulationMilliseconds:F2} ms / Update";
        values[11] = $"{inputRate:F1} 次/s";
        values[12] = $"↓ {receiveKiB:F2} / ↑ {sendKiB:F2} KiB/s";
        values[13] = $"{gameClient.KcpSendQueue} / {gameClient.KcpSendBuffer}";
        values[14] = $"{gameClient.KcpReceiveQueue} / {gameClient.KcpReceiveBuffer}";
        values[15] = gameClient.HasDesync ? $"失步 · 首次第 {gameClient.FirstDesyncFrame} 帧"
            : gameClient.HashCheckCount > 0 ? "一致 · XXH3_128bits" : "等待快照";
        values[16] = gameClient.HashCheckCount > 0 ? $"{gameClient.LastHashFrame} / {gameClient.HashCheckCount}" : "—";
        values[17] = $"{maxReconciliationMilliseconds:F2} ms / Update";
        values[18] = gameClient.HashCheckCount > 0 ? gameClient.LocalStateHash.ToString() : "—";
        values[19] = gameClient.HashCheckCount > 0 ? gameClient.ServerStateHash.ToString() : "—";
        values[20] = gameClient.HashMismatchCount.ToString();
        values[21] = gameClient.IsJoined ? $"{gameClient.ConfirmedFrame} / {gameClient.PredictionDepth} / 上限 {ClientPrediction.MaxPredictionFrames}" : "—";
        values[22] = $"{gameClient.RollbackCount} / {gameClient.LastRollbackDepth} 帧";
        values[23] = gameClient.SnapshotRequestCount + (gameClient.IsRecovering ? " · 恢复中" : "");
        values[24] = gameClient.IsJoined ? $"{gameClient.TargetPredictionDepth} / {gameClient.ArrivalJitterFrames} Tick" : "—";
        values[25] = gameClient.InputFeedbackCount > 0
            ? (gameClient.HasFreshInputFeedback ? "" : "旧反馈 · ")
                + $"{gameClient.LastInputArrivalLead:+0;-0;0} Tick / {gameClient.LateInputCount} / {gameClient.InputFeedbackCount}" : "等待反馈";
        values[26] = gameClient.InputFeedbackCount == 0 ? "等待反馈"
            : $"{gameClient.InputFeedbackSampleCount} 份 / {gameClient.InputFeedbackAgeSeconds * 1000:F0} ms";
        errorText = gameClient.LastError.Replace('\n', ' ').Replace('\r', ' ');
        if (errorText.Length > 100) errorText = errorText.Substring(0, 100) + "…";
    }

    private void SaveCounters()
    {
        previousReceivedFrames = gameClient.ReceivedFrameCount;
        previousSimulatedFrames = gameClient.SimulatedFrameCount;
        previousInputs = gameClient.SentInputCount;
        previousReceivedBytes = gameClient.ReceivedBytes;
        previousSentBytes = gameClient.SentBytes;
    }

    private void OnGUI()
    {
        if (!visible) return;

        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        int previousDepth = GUI.depth;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -100;
        Rect bounds = GetBounds();
        GUI.color = new Color(0.06f, 0.07f, 0.09f, 0.94f);
        GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUILayout.BeginArea(new Rect(bounds.x + 12f, bounds.y + 8f, bounds.width - 24f, bounds.height - 16f));
        GUILayout.Label("联机调试   ·   F3 显示 / 隐藏", titleStyle);
        scrollPosition = GUILayout.BeginScrollView(scrollPosition, false, false,
            GUIStyle.none, GUI.skin.verticalScrollbar);
        for (int group = 0; group < groups.Length; group++)
        {
            GUILayout.Space(6f);
            bool expanded = groups[group].Expanded;
            bool validation = group == groups.Length - 1;
            string title = (expanded ? "▼  " : "▶  ") + groups[group].Title;
            if (validation)
            {
                title += "  ·  " + values[15];
                if (gameClient.HasDesync) GUI.color = new Color(1f, 0.45f, 0.35f);
            }
            if (GUILayout.Button(title, groupStyle)) groups[group].Expanded = !expanded;
            GUI.color = Color.white;
            // 本次事件沿用布局时的展开状态，下次 Layout 再应用折叠，避免控件数量突变。
            if (!expanded) continue;
            foreach (int row in groups[group].Rows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(labels[row], labelStyle, labelWidth);
                if (row == 15 && gameClient.HasDesync) GUI.color = new Color(1f, 0.45f, 0.35f);
                GUILayout.Label(values[row], row == 18 || row == 19 ? hashStyle : valueStyle);
                GUI.color = Color.white;
                GUILayout.EndHorizontal();
            }
        }
        GUILayout.Space(6f);
        GUILayout.Label("更新耗时含收帧、协调、采样与预测；协调含回放和哈希。预测错误正常纠正，失步仅指权威重放后哈希不同。", noteStyle);
        if (errorText.Length > 0)
            GUILayout.Label("最近错误：" + errorText, noteStyle);
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.depth = previousDepth;
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    private Rect GetBounds()
    {
        int rows = 0;
        foreach (var group in groups)
            if (group.Expanded) rows += group.Rows.Length;
        float height = 28f + groups.Length * (GroupHeight + 6f) + rows * RowHeight + 64f
            + (errorText.Length > 0 ? 64f : 0f);
        return new Rect(position.x, position.y,
            Mathf.Min(Width, Mathf.Max(1f, Screen.width / scale - position.x - 12f)),
            Mathf.Min(height, Mathf.Max(1f, Screen.height / scale - position.y - 12f)));
    }

    private bool ContainsScreenPoint(Vector2 point)
        => isActiveAndEnabled && visible
            && GetBounds().Contains(new Vector2(point.x / scale, (Screen.height - point.y) / scale));
}
