using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Game;
using Zelda.Protocol;

namespace Zelda.Client
{
    /// <summary>常驻客户端入口：持有外围会话与房间流程，协调界面和单场战斗的生灭。</summary>
    [DisallowMultipleComponent]
    [NoAutoStaticsCleanup] // 常驻入口的静态引用由 Awake / OnDestroy 成对维护。
    public sealed class ClientBootstrap : MonoBehaviour
    {
        public const string LoginScenePath = "Assets/GameAsset/Scenes/Login.unity";
        public const string LobbyScenePath = "Assets/GameAsset/Scenes/Lobby.unity";
        public const string BattleScenePath = "Assets/GameAsset/Scenes/sandBox001.unity";

        [SerializeField] private LoginView loginView;
        [SerializeField] private string lobbyBaseUrl = LobbyClient.DefaultBaseUrl;
        [SerializeField, Min(1)] private int requestTimeoutSeconds = 15;

        public static ClientBootstrap Instance { get; private set; }
        public ClientGameFlow Flow { get; private set; }
        public LobbyClient Lobby { get; private set; }
        public ClientRooms Rooms { get; private set; }
        public LobbyBattleJoinInfo BattleAdmission { get; private set; }

        private LobbyView lobbyView;
        private GameClient battleClient;
        private CancellationTokenSource lifetime;
        private CancellationToken lifetimeToken;
        private bool navigating;
        private bool returning;
        private string attemptedMatchId;
        private string battleRoomId;
        private CancellationTokenSource battleEntry;
        private UniTaskCompletionSource battleEntryFinished;

        public bool IsLeavingBattle => returning;
        public string BattleFeedback
        {
            get
            {
                if (returning) return "正在离开房间…";
                BattleStatus? current = battleClient != null ? battleClient.Proc.CurrentBattleStatus : null;
                if (!current.HasValue) return "正在加载场景…";
                BattleStatus status = current.Value;
                switch (status.Phase)
                {
                    case BattlePhase.Warmup:
                        return $"等待成员准备 {status.ReadyPlayers}/{status.ExpectedPlayers}";
                    case BattlePhase.Countdown:
                        return $"开始对战 {status.CountdownSeconds}";
                    case BattlePhase.Playing:
                        return "对战中";
                    default:
                        return "本场对战已结束";
                }
            }
        }

        private void Awake()
        {
            // 返回登录场景时只保留原来的会话拥有者，新入口不重复创建服务。
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            if (loginView == null)
                throw new InvalidOperationException("客户端启动入口未绑定登录界面。");

            Lobby = new LobbyClient(lobbyBaseUrl, requestTimeoutSeconds);
            Flow = new ClientGameFlow();
            Rooms = new ClientRooms(Lobby);
            Rooms.Changed += OnRoomsChanged;
            lifetime = new CancellationTokenSource();
            lifetimeToken = lifetime.Token;
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            BindLogin(loginView);
        }

        private void Start()
        {
            if (Instance != this) return;
            // 当前使用包内资源；YooAsset 与 HybridCLR 接入后在此完成真实启动准备。
            Flow.CompleteBoot();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == LoginScenePath)
            {
                lobbyView = null;
                BindLogin(FindView<LoginView>(scene));
            }
            else if (scene.path == LobbyScenePath && Lobby.Session != null)
            {
                loginView = null;
                var view = FindView<LobbyView>(scene);
                view.Bind(Flow, Lobby, Rooms, () => NavigateAsync(ClientStage.Login));
                lobbyView = view;
            }
            else if (scene.path == BattleScenePath && Flow.Stage == ClientStage.BattleLoading)
            {
                lobbyView = null;
                battleClient = FindView<GameClient>(scene);
            }
        }

        private void BindLogin(LoginView view)
        {
            if (loginView != null && loginView != view) loginView.Unbind();
            loginView = view;
            view.Bind(Flow, Lobby, () => NavigateAsync(ClientStage.Lobby));
        }

        private static T FindView<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private async UniTask NavigateAsync(ClientStage target)
        {
            if (navigating) return;
            if (target == ClientStage.Lobby ? Flow.Stage != ClientStage.Login
                : Flow.Stage != ClientStage.Lobby && Flow.Stage != ClientStage.Room && Flow.Stage != ClientStage.Returning)
                throw new InvalidOperationException($"当前客户端阶段为 {Flow.Stage}，不能进入 {target}。");

            navigating = true;
            try
            {
                // 重试进入大厅也要确认会话有效；导航不随登录界面销毁而取消。
                if (target == ClientStage.Lobby) await Lobby.GetMeAsync(lifetimeToken);
                Rooms.Clear();
                attemptedMatchId = null;
                string path = target == ClientStage.Lobby ? LobbyScenePath : LoginScenePath;
                await LoadSceneAsync(path);
                lifetimeToken.ThrowIfCancellationRequested();
                if (target == ClientStage.Lobby)
                {
                    if (lobbyView == null) throw new InvalidOperationException("大厅界面尚未绑定。");
                    Flow.EnterLobby();
                }
                else Flow.ReturnToLogin();
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { }
            catch (LobbyApiException) { throw; }
            catch (Exception error)
            {
                Debug.LogError("场景切换失败：" + error.GetType().Name, this);
                if (SceneManager.GetActiveScene().path != LoginScenePath)
                    await LoadSceneAsync(LoginScenePath);
                lifetimeToken.ThrowIfCancellationRequested();
                Flow.ReturnToLogin();
                if (loginView != null) loginView.ShowMessage("场景加载失败，请重试。");
            }
            finally
            {
                navigating = false;
                if (!lifetimeToken.IsCancellationRequested && Flow.Stage == ClientStage.Lobby) Rooms.Activate();
            }
        }

        private void OnRoomsChanged()
        {
            if (navigating || Flow.Stage != ClientStage.Lobby && Flow.Stage != ClientStage.Room) return;
            if (Lobby.Session == null)
            {
                NavigateAsync(ClientStage.Login).Forget();
                return;
            }
            if (Rooms.Current == null)
            {
                if (Flow.Stage == ClientStage.Room) Flow.LeaveRoom();
            }
            else
            {
                if (Flow.Stage == ClientStage.Lobby) Flow.EnterRoom();
                if (Rooms.Current.state == "inBattle" && !Rooms.IsBusy
                    && Rooms.Current.matchId != attemptedMatchId)
                    EnterBattleAsync(Rooms.Current).Forget();
            }
        }

        private async UniTask EnterBattleAsync(LobbyRoom room)
        {
            if (navigating || returning || Flow.Stage != ClientStage.Room) return;
            navigating = true;
            Rooms.Deactivate();
            attemptedMatchId = room.matchId;
            battleRoomId = room.roomId;
            var entry = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
            var finished = new UniTaskCompletionSource();
            battleEntry = entry;
            battleEntryFinished = finished;
            CancellationToken token = entry.Token;
            string failure = null;
            try
            {
                Flow.BeginBattleLoading();
                BattleAdmission = await Lobby.GetBattleJoinInfoAsync(room.roomId, token);
                token.ThrowIfCancellationRequested();
                if (BattleAdmission.matchId != room.matchId)
                    throw new LobbyApiException(409, "battle_not_ready", "房间对战已变化，请重新确认房间。");
                // Unity 的场景加载不会随入场取消而停止；离场必须等它完成后再加载大厅。
                await LoadSceneAsync(BattleScenePath);
                token.ThrowIfCancellationRequested();
                if (battleClient == null) throw new InvalidOperationException("测试场景缺少战斗连接入口。");
                await WaitForBattleStartAsync(battleClient.Proc, token);
                token.ThrowIfCancellationRequested();
                BattleAdmission = null;
                Flow.EnterBattle();
                WatchBattleAsync(battleClient).Forget();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                failure = error is LobbyApiException api ? api.Message : "进入游戏场景失败，请返回大厅重试。";
                if (!(error is LobbyApiException)) Debug.LogError("进入对战异常：" + error.GetType().Name, this);
            }
            finally
            {
                BattleAdmission = null;
                battleEntry = null;
                battleEntryFinished = null;
                navigating = false;
                entry.Dispose();
                finished.TrySetResult();
            }
            if (failure != null && !lifetimeToken.IsCancellationRequested && !returning)
                await ReturnToRoomAsync(failure);
        }

        // 场景加载由上层负责；这里仅等待当前连接首快照、上报Loaded和服务器开战状态。
        private static async UniTask WaitForBattleStartAsync(ClientProc proc, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!proc.IsJoined)
            {
                token.ThrowIfCancellationRequested();
                if (proc.Root.Game.State == GameState.Ready)
                    throw new LobbyApiException(0, "battle_disconnected", BattleFailure(proc));
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    throw new LobbyApiException(0, "battle_timeout", "连接战斗服务器超时，请检查网络或 UDP 端口。");
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            proc.ReportBattleLoaded();
            while (proc.CurrentBattleStatus?.Phase != BattlePhase.Playing)
            {
                token.ThrowIfCancellationRequested();
                if (proc.Root.Game.State == GameState.Ready)
                    throw new LobbyApiException(0, "battle_disconnected", BattleFailure(proc));
                if (proc.CurrentBattleStatus?.Phase == BattlePhase.Ended)
                    throw new LobbyApiException(409, "battle_ended", "本场对战已结束，请重新准备。");
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            token.ThrowIfCancellationRequested();
        }

        private static string BattleFailure(ClientProc proc) => string.IsNullOrEmpty(proc.LastError)
            ? "与战斗服务器的连接已断开。" : proc.LastError;

        private async UniTask WatchBattleAsync(GameClient client)
        {
            try
            {
                await UniTask.WaitUntil(() => client == null || client.Root.Game.State == GameState.Ready
                    || client.Proc.CurrentBattleStatus?.Phase == BattlePhase.Ended,
                    cancellationToken: lifetimeToken);
                if (Flow.Stage == ClientStage.Battle && !navigating)
                    await ReturnToRoomAsync(client == null ? "本场连接已结束。" : BattleFailure(client.Proc));
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { }
        }

        public async UniTask ReturnToRoomAsync(string message = "已离开本场对战。")
        {
            if (returning || Flow.Stage != ClientStage.Battle && Flow.Stage != ClientStage.BattleLoading) return;
            returning = true;
            Rooms.ShowMessage("正在离开房间…");
            string roomId = battleRoomId ?? Rooms.Current?.roomId;
            UniTaskCompletionSource entryFinished = battleEntryFinished;
            async UniTask LeaveAsync()
            {
                if (roomId == null || Lobby.Session == null) return;
                try { await Lobby.LeaveRoomAsync(roomId, lifetimeToken); }
                catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { throw; }
                catch (Exception error)
                {
                    // 超时不能证明离场失败；后续读取真实归属，绝不重入已尝试的 MatchId。
                    if (!(error is LobbyApiException api) || api.StatusCode != 401)
                        message = "离场结果未知，请刷新房间确认。";
                    if (!(error is LobbyApiException)) Debug.LogError("离开房间异常：" + error.GetType().Name, this);
                }
            }
            try
            {
                // 离场通知立即发出，让其他玩家不必等本机场景加载；导航仍等旧加载真正结束。
                UniTask leave = LeaveAsync();
                battleEntry?.Cancel();
                await UniTask.WhenAll(entryFinished != null ? entryFinished.Task : UniTask.CompletedTask, leave);
                lifetimeToken.ThrowIfCancellationRequested();
                navigating = true;
                Rooms.Deactivate();
                Flow.BeginReturning();
                if (battleClient != null) battleClient.Proc.Disconnect();
                battleClient = null;
                BattleAdmission = null;
                Rooms.Clear();
                battleRoomId = null;
                bool loggedIn = Lobby.Session != null;
                await LoadSceneAsync(loggedIn ? LobbyScenePath : LoginScenePath);
                if (loggedIn) Flow.CompleteReturning(hasRoom: false);
                else Flow.ReturnToLogin();
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                Debug.LogError("返回房间场景失败：" + error.GetType().Name, this);
                await LoadSceneAsync(LoginScenePath);
                Rooms.Clear();
                Flow.ReturnToLogin();
                loginView.ShowMessage("返回大厅场景失败，请重新进入大厅。");
            }
            finally
            {
                navigating = false;
                returning = false;
            }
            if (lifetimeToken.IsCancellationRequested || Flow.Stage == ClientStage.Login) return;
            if (Lobby.Session == null) await NavigateAsync(ClientStage.Login);
            else Rooms.Activate(message);
        }

        private async UniTask LoadSceneAsync(string path)
        {
            if (!Application.CanStreamedLevelBeLoaded(path))
                throw new InvalidOperationException("场景未加入构建列表：" + path);
            await SceneManager.LoadSceneAsync(path, LoadSceneMode.Single)
                .ToUniTask(cancellationToken: lifetimeToken);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            lifetime.Cancel();
            Rooms.Changed -= OnRoomsChanged;
            if (loginView != null) loginView.Unbind();
            if (lobbyView != null) lobbyView.Unbind();
            Lobby?.Dispose();
            Rooms.Dispose();
            BattleAdmission = null;
            Flow?.Dispose();
            lifetime.Dispose();
        }
    }
}
