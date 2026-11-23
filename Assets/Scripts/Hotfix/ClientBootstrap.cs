using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using YooAsset;
using Zelda.Game;
using Zelda.Protocol;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Physics;

namespace Zelda.Client
{
    /// <summary>常驻客户端入口：持有外围会话与房间流程，协调界面和单场战斗的生灭。</summary>
    [DisallowMultipleComponent]
    public sealed class ClientBootstrap : MonoBehaviour
    {
        private const string ConfigPath = ClientContent.ConfigAssetDirectory + "/";

        private LoginView loginView;
        private AssetHandle battleCatalog;
        private IReadOnlyDictionary<string, string> configs;
        private string configHash;
        private bool ownsContent;

        public static ClientBootstrap Instance { get; private set; }
        public ClientGameFlow Flow { get; private set; }
        public LobbyClient Lobby { get; private set; }
        public ClientRooms Rooms { get; private set; }
        private ClientContent Content { get; set; }

        private LobbyView lobbyView;
        private GameClient battleClient;
        private CancellationTokenSource lifetime;
        private CancellationToken lifetimeToken;
        private bool navigating;
        private string attemptedMatchId;
        private string battleRoomId;
        private CancellationTokenSource battleEntryCts;
        private UniTaskCompletionSource activeBattleEntry;

        public bool IsLeavingBattle => Flow.Stage == ClientStage.Returning;
        public bool CanReturnToRoom => Flow.Stage == ClientStage.BattleLoading
            || Flow.Stage == ClientStage.Battle || Flow.Stage == ClientStage.Settlement;
        public string BattleFeedback
        {
            get
            {
                if (IsLeavingBattle) return "正在返回房间…";
                if (Flow.Stage == ClientStage.Settlement) return "本场已结束，即将返回房间。";
                BattleStatus? current = battleClient != null ? battleClient.Proc.CurrentBattleStatus : null;
                if (!current.HasValue) return battleClient == null ? Rooms.Feedback : "正在加载场景…";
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

        public static async UniTask StartAsync(ClientContent content, string lobbyBaseUrl, int requestTimeoutSeconds, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var host = new GameObject("ClientSession");
            DontDestroyOnLoad(host);
            var session = host.AddComponent<ClientBootstrap>();
            try
            {
                await session.InitializeAsync(content, lobbyBaseUrl, requestTimeoutSeconds);
                session.ownsContent = true;
            }
            catch
            {
                Destroy(host);
                throw;
            }
        }

        private async UniTask InitializeAsync(ClientContent content, string lobbyBaseUrl, int requestTimeoutSeconds)
        {
            Content = content;
            Lobby = new LobbyClient(lobbyBaseUrl, requestTimeoutSeconds);
            Flow = new ClientGameFlow();
            Rooms = new ClientRooms(Lobby);
            Rooms.Changed += OnRoomsChanged;
            lifetime = new CancellationTokenSource();
            lifetimeToken = lifetime.Token;
            Instance = this;
            Flow.CompleteBoot();
            configs = ReadConfigs();
            configHash = ConfigFingerprint.Compute(configs);
            var unload = Content.Package.UnloadUnusedAssetsAsync();
            await unload;
            lifetimeToken.ThrowIfCancellationRequested();
            if (unload.Status != EOperationStatus.Succeeded)
                throw new IOException("释放配置资源失败。" + unload.Error);
            Debug.Log($"BattleContent configs: {configs.Count}, config hash {configHash}.", this);
            Flow.CompleteHotUpdate();
            await LoadLoginAsync();
        }

        private IReadOnlyDictionary<string, string> ReadConfigs()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AssetInfo info in Content.Package.GetAllAssetInfos())
            {
                string path = info.AssetPath;
                if (!path.StartsWith(ConfigPath, StringComparison.Ordinal)
                    || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                using AssetHandle handle = Content.Package.LoadAssetSync<TextAsset>(path);
                TextAsset asset = handle.GetAssetObject<TextAsset>();
                if (handle.Status != EOperationStatus.Succeeded || asset == null)
                    throw new InvalidDataException($"加载配置失败：{path}。{handle.Error}");
                result.Add(path.Substring(ConfigPath.Length), asset.text);
            }
            if (!result.ContainsKey(PhysicsLayerConfig.FileName))
                throw new InvalidDataException("战斗资源缺少交互层配置。");
            return result;
        }

        private UniTask LoadLoginAsync(MenuPageLayout outgoing = null, MenuPageLayout.Backdrop? backdrop = null) =>
            LoadMenuSceneAsync(ClientContent.LoginScenePath, outgoing, backdrop.HasValue, scene =>
            {
                var view = FindView<LoginView>(scene);
                view.Bind(Flow, Lobby, EnterLobbyAsync);
                EnterMenu(view, backdrop);
                lobbyView = null;
                loginView = view;
            });

        private UniTask LoadLobbyAsync(MenuPageLayout outgoing = null, MenuPageLayout.Backdrop? backdrop = null)
        {
            if (Lobby.Session == null) throw new InvalidOperationException("进入大厅前必须登录。");
            return LoadMenuSceneAsync(ClientContent.LobbyScenePath, outgoing, backdrop.HasValue, scene =>
            {
                var view = FindView<LobbyView>(scene);
                view.Bind(Flow, Lobby, Rooms, ReturnToLoginAsync,
                    () => BattleFeedback, () => CanReturnToRoom, () => ReturnToRoomAsync());
                EnterMenu(view, backdrop);
                loginView = null;
                lobbyView = view;
            });
        }

        private static void EnterMenu(Component view, MenuPageLayout.Backdrop? backdrop)
        {
            if (backdrop.HasValue && view.TryGetComponent<MenuPageLayout>(out var menu))
                menu.EnterFrom(backdrop.Value);
        }

        private BattleRoomNavigationState ReadBattleNavigationState() => new BattleRoomNavigationState(
            CanReturnToRoom, IsLeavingBattle, Flow.Stage == ClientStage.BattleLoading, Flow.Stage == ClientStage.Battle, BattleFeedback);

        private void RequestReturnToRoom() => ReturnToRoomAsync().Forget();

        private static T FindView<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private async UniTask EnterLobbyAsync()
        {
            if (navigating || lifetimeToken.IsCancellationRequested) return;
            if (Flow.Stage != ClientStage.Login)
                throw new InvalidOperationException($"当前客户端阶段为 {Flow.Stage}，不能进入大厅。");

            MenuPageLayout outgoing = null;
            MenuPageLayout.Backdrop? backdrop = null;
            navigating = true;
            try
            {
                // 重试进入大厅也要确认会话有效；导航不随登录界面销毁而取消。
                await Lobby.GetMeAsync(lifetimeToken);
                lifetimeToken.ThrowIfCancellationRequested();
                Rooms.Clear();
                if (loginView != null && loginView.TryGetComponent(out outgoing)) backdrop = outgoing.PlayFormExit();
                attemptedMatchId = null;
                await LoadLobbyAsync(outgoing, backdrop);
                Flow.EnterLobby();
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { }
            catch (LobbyApiException) { throw; }
            catch (Exception error)
            {
                if (lifetimeToken.IsCancellationRequested) return;
                Debug.LogError("场景切换失败：" + error.GetType().Name, this);
                if (outgoing != null && backdrop.HasValue) outgoing.RestoreForm();
                if (SceneManager.GetActiveScene().path != ClientContent.LoginScenePath || loginView == null)
                {
                    try { await LoadLoginAsync(); }
                    catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { return; }
                }
                if (lifetimeToken.IsCancellationRequested) return;
                Rooms.Clear();
                Flow.ReturnToLogin();
                loginView.ShowMessage("场景加载失败，请重试。");
            }
            finally
            {
                navigating = false;
                if (!lifetimeToken.IsCancellationRequested && Flow.Stage == ClientStage.Lobby) Rooms.Activate();
            }
        }

        private async UniTask ReturnToLoginAsync()
        {
            if (navigating || IsLeavingBattle || lifetimeToken.IsCancellationRequested) return;
            if (Flow.Stage != ClientStage.Lobby && Flow.Stage != ClientStage.Room)
                throw new InvalidOperationException($"当前客户端阶段为 {Flow.Stage}，不能返回登录。");

            MenuPageLayout outgoing = null;
            MenuPageLayout.Backdrop? backdrop = null;
            navigating = true;
            try
            {
                Rooms.Deactivate();
                if (lobbyView != null && lobbyView.TryGetComponent(out outgoing)) backdrop = outgoing.PlayFormExit();
                attemptedMatchId = null;
                await LoadLoginAsync(outgoing, backdrop);
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                if (lifetimeToken.IsCancellationRequested) return;
                Debug.LogError("场景切换失败：" + error.GetType().Name, this);
                if (SceneManager.GetActiveScene().path != ClientContent.LoginScenePath || loginView == null)
                {
                    try { await LoadLoginAsync(outgoing, backdrop); }
                    catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { return; }
                    catch (Exception) when (!lifetimeToken.IsCancellationRequested && lobbyView != null)
                    {
                        if (outgoing != null && backdrop.HasValue) outgoing.RestoreForm();
                        Rooms.Clear();
                        Rooms.ShowMessage("登录界面加载失败，请再次点击退出登录。");
                        return;
                    }
                }
            }
            finally { navigating = false; }

            if (lifetimeToken.IsCancellationRequested) return;
            Rooms.Clear();
            Flow.ReturnToLogin();
        }

        private void OnRoomsChanged()
        {
            if (navigating || Flow.Stage != ClientStage.Lobby && Flow.Stage != ClientStage.Room) return;
            if (Lobby.Session == null)
            {
                ReturnToLoginAsync().Forget();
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
            if (navigating || activeBattleEntry != null || Flow.Stage != ClientStage.Room
                || lifetimeToken.IsCancellationRequested) return;
            using var entry = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
            var finished = new UniTaskCompletionSource();
            battleEntryCts = entry;
            activeBattleEntry = finished;
            CancellationToken token = entry.Token;
            string failure = null;
            try
            {
                attemptedMatchId = room.matchId;
                battleRoomId = room.roomId;
                Rooms.Deactivate();
                Flow.BeginBattleLoading();
                token.ThrowIfCancellationRequested();
                Rooms.ShowMessage("正在获取本场入场凭据…");
                var admission = await GetBattleAdmissionAsync(room.roomId, token);
                token.ThrowIfCancellationRequested();
                if (admission.matchId != room.matchId)
                    throw new LobbyApiException(409, "battle_not_ready", "房间对战已变化，请重新确认房间。");
                Rooms.ShowMessage("正在加载场景…");
                if (admission.protocolVersion != MessageCodec.Version)
                    throw new LobbyApiException(409, "protocol_mismatch", "战斗服与客户端协议版本不一致，请同步程序版本。");
                if (!string.Equals(configHash, admission.configHash, StringComparison.Ordinal))
                    throw new LobbyApiException(409, "config_mismatch", "战斗服与客户端配置不一致，请同步完整的 Configs 目录。");
                battleCatalog = Content.Package.LoadAssetAsync<PrefabCatalog>(ClientContent.CatalogPath);
                await battleCatalog;
                token.ThrowIfCancellationRequested();
                if (battleCatalog.Status != EOperationStatus.Succeeded || battleCatalog.GetAssetObject<PrefabCatalog>() == null)
                    throw new InvalidDataException("加载战斗预制体目录失败。" + battleCatalog.Error);

                // Unity 的场景加载不会随入场取消而停止；离场等加载完成后再加载大厅。
                await Content.LoadSceneAsync(ClientContent.BattleScenePath);
                token.ThrowIfCancellationRequested();
                Scene scene = SceneManager.GetActiveScene();
                battleClient = FindView<GameClient>(scene);
                lobbyView = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var view in root.GetComponentsInChildren<BattleNavigationView>(true))
                        view.BindRoomNavigation(ReadBattleNavigationState, RequestReturnToRoom);
                    foreach (var view in root.GetComponentsInChildren<BattleRoyaleHud>(true))
                        view.BindRoomNavigation(ReadBattleNavigationState, RequestReturnToRoom);
                }
                if (!DateTimeOffset.TryParse(admission.expiresAtUtc, out DateTimeOffset expiresAt)
                    || expiresAt <= DateTimeOffset.UtcNow)
                    throw new LobbyApiException(409, "battle_ticket_expired", "本场入场凭据已过期，请返回房间重新开局。");
                var request = new JoinRequest(configHash, matchId: admission.matchId,
                    accountId: admission.accountId, joinTicket: admission.joinTicket);
                if (!battleClient.ConnectFromRoom(admission.host, admission.port, request,
                    configs, battleCatalog.GetAssetObject<PrefabCatalog>()))
                    throw new LobbyApiException(0, "battle_disconnected", BattleFailure(battleClient.Proc));
                await WaitForBattleStartAsync(battleClient.Proc, token);
                token.ThrowIfCancellationRequested();
                Flow.EnterBattle();
                WatchBattleAsync(battleClient).Forget();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (LobbyApiException error) { failure = error.Message; }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested)
                {
                    Debug.LogError("进入对战异常：" + error.GetType().Name, this);
                    failure = "进入游戏场景失败，请返回大厅重试。";
                }
            }
            finally
            {
                activeBattleEntry = null;
                battleEntryCts = null;
                finished.TrySetResult();
            }
            if (failure != null) await ReturnToRoomAsync(failure, notifyBattle: false);
        }

        private async UniTask<LobbyBattleJoinInfo> GetBattleAdmissionAsync(string roomId, CancellationToken token)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                try { return await Lobby.GetBattleJoinInfoAsync(roomId, token); }
                catch (LobbyApiException error) when (error.Code != "invalid_response"
                    && (error.StatusCode == 0 || error.StatusCode == 408 || error.StatusCode == 429
                        || error.StatusCode >= 500))
                {
                    // 获取票据是只读请求，实际消费发生在战斗服握手时。
                    Rooms.ShowMessage("暂时无法获取入场凭据，正在重试…");
                    await UniTask.Delay(TimeSpan.FromSeconds(Math.Max(2, error.RetryAfterSeconds)),
                        ignoreTimeScale: true, cancellationToken: token);
                }
            }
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
            while (proc.CurrentBattleStatus?.Phase != BattlePhase.Playing && !HasFinishedMatch(proc))
            {
                token.ThrowIfCancellationRequested();
                if (proc.Root.Game.State == GameState.Ready)
                    throw new LobbyApiException(0, "battle_disconnected", BattleFailure(proc));
                if (IsBattleOver(proc))
                    throw new LobbyApiException(409, "battle_ended", "本场对战已结束，请重新准备。");
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            token.ThrowIfCancellationRequested();
        }

        private static string BattleFailure(ClientProc proc) => string.IsNullOrEmpty(proc.LastError)
            ? "与战斗服务器的连接已断开。" : proc.LastError;

        private static bool HasFinishedMatch(ClientProc proc)
        {
            BattleMatchSnapshot match = proc.ConfirmedSnapshot?.Match;
            return match?.Phase == BattleMatchPhase.Finished
                && match.Participants.Any(participant => participant.PlayerId == proc.PlayerId);
        }

        private static bool IsBattleOver(ClientProc proc)
        {
            BattleMatchPhase phase = proc.ConfirmedSnapshot?.Match?.Phase ?? BattleMatchPhase.None;
            return phase == BattleMatchPhase.Finished || phase == BattleMatchPhase.Cancelled
                || phase == BattleMatchPhase.None && proc.CurrentBattleStatus?.Phase == BattlePhase.Ended;
        }

        private async UniTask WatchBattleAsync(GameClient client)
        {
            try
            {
                await UniTask.WaitUntil(() => client == null || client.Root.Game.State == GameState.Ready
                    || IsBattleOver(client.Proc),
                    cancellationToken: lifetimeToken);
                if (Flow.Stage != ClientStage.Battle || !ReferenceEquals(battleClient, client)) return;
                if (client != null && HasFinishedMatch(client.Proc))
                {
                    Flow.EnterSettlement();
                    await UniTask.Delay(TimeSpan.FromSeconds(8), ignoreTimeScale: true, cancellationToken: lifetimeToken);
                    if (Flow.Stage == ClientStage.Settlement && ReferenceEquals(battleClient, client))
                        await ReturnToRoomAsync("本场已结束，请重新准备。");
                }
                else await ReturnToRoomAsync(client == null ? "本场连接已结束。"
                    : IsBattleOver(client.Proc) ? "本场已取消或结束，请重新准备。" : BattleFailure(client.Proc),
                    notifyBattle: false);
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { }
        }

        public async UniTask ReturnToRoomAsync(string message = "已离开本场对战。", bool notifyBattle = true)
        {
            if (lifetimeToken.IsCancellationRequested || !CanReturnToRoom) return;
            string roomId = battleRoomId;
            string matchId = attemptedMatchId;
            UniTask entryFinished = activeBattleEntry?.Task ?? UniTask.CompletedTask;
            Flow.BeginReturning();
            Rooms.ShowMessage("正在返回房间…");
            async UniTask LeaveAsync()
            {
                if (!notifyBattle || roomId == null || Lobby.Session == null) return;
                try { await Lobby.ReturnFromBattleAsync(roomId, matchId, lifetimeToken); }
                catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { throw; }
                catch (Exception error)
                {
                    // 超时不能证明离场失败；后续读取真实归属，绝不重入已尝试的 MatchId。
                    if (!(error is LobbyApiException api) || api.StatusCode != 401 && api.StatusCode != 404)
                        message = "离场结果未知，请刷新房间确认。";
                    if (!(error is LobbyApiException)) Debug.LogError("离开房间异常：" + error.GetType().Name, this);
                }
            }
            try
            {
                // 离场通知立即发出，让其他玩家不必等本机场景加载；导航仍等旧加载真正结束。
                UniTask leave = LeaveAsync();
                if (battleClient != null) battleClient.Proc.Disconnect();
                battleEntryCts?.Cancel();
                await entryFinished;
                await leave;
                lifetimeToken.ThrowIfCancellationRequested();
                battleClient = null;
                Rooms.Clear();
                battleRoomId = null;
                if (Lobby.Session != null)
                {
                    try { await Rooms.RestoreAsync(lifetimeToken); }
                    catch (LobbyApiException error)
                    {
                        if (error.StatusCode != 401) message = "暂时无法读取原房间，请刷新确认。";
                    }
                }
                if (Lobby.Session != null)
                {
                    await LoadLobbyAsync();
                    Flow.CompleteReturning(Rooms.Current != null);
                }
                else
                {
                    await LoadLoginAsync();
                    Flow.ReturnToLogin();
                }
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                if (lifetimeToken.IsCancellationRequested) return;
                Debug.LogError("返回房间场景失败：" + error.GetType().Name, this);
                try { await LoadLoginAsync(); }
                catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested) { return; }
                if (lifetimeToken.IsCancellationRequested) return;
                Rooms.Clear();
                Flow.ReturnToLogin();
                loginView.ShowMessage("返回大厅场景失败，请重新进入大厅。");
            }
            if (lifetimeToken.IsCancellationRequested || Flow.Stage == ClientStage.Login) return;
            if (Lobby.Session == null) await ReturnToLoginAsync();
            else Rooms.Activate(message);
        }

        private async UniTask LoadMenuSceneAsync(string path, MenuPageLayout outgoing, bool waitForExit, Action<Scene> onSceneLoaded)
        {
            lifetimeToken.ThrowIfCancellationRequested();
            Func<bool> canActivate = waitForExit
                ? () => lifetimeToken.IsCancellationRequested || outgoing == null || !outgoing.HasPendingTransition
                : null;
            Scene boundScene = default;
            ExceptionDispatchInfo bindingError = null;

            // YooAsset 的等待可能跨过新场景的首帧。视图与幕布在 Unity 激活场景时一起接管。
            void BindTargetScene(Scene scene, LoadSceneMode mode)
            {
                if (mode != LoadSceneMode.Single || scene.path != path || lifetimeToken.IsCancellationRequested
                    || boundScene.IsValid() || bindingError != null) return;
                try
                {
                    onSceneLoaded(scene);
                    boundScene = scene;
                }
                catch (Exception error) { bindingError = ExceptionDispatchInfo.Capture(error); }
            }

            SceneManager.sceneLoaded += BindTargetScene;
            try { await Content.LoadSceneAsync(path, canActivate); }
            catch (Exception) when (lifetimeToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(lifetimeToken);
            }
            finally { SceneManager.sceneLoaded -= BindTargetScene; }
            lifetimeToken.ThrowIfCancellationRequested();
            bindingError?.Throw();
            if (!boundScene.IsValid() || boundScene != SceneManager.GetActiveScene())
                throw new InvalidOperationException($"场景已加载但界面未绑定：{path}。");
            ReleaseBattleCatalog();
        }

        private void ReleaseBattleCatalog()
        {
            if (battleCatalog == null) return;
            battleCatalog.Release();
            battleCatalog = null;
            Content.Package.UnloadUnusedAssetsAsync();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            lifetime.Cancel();
            Rooms.Changed -= OnRoomsChanged;
            if (loginView != null) loginView.Unbind();
            if (lobbyView != null) lobbyView.Unbind();
            Lobby?.Dispose();
            Rooms.Dispose();
            ReleaseBattleCatalog();
            if (ownsContent) Content.Dispose();
            Flow?.Dispose();
            lifetime.Dispose();
        }
    }
}
