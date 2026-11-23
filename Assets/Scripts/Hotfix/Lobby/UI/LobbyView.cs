using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zelda.Client
{
    /// <summary>将大厅、房内控件的操作意图连接到常驻房间流程。</summary>
    [DisallowMultipleComponent]
    public sealed class LobbyView : MonoBehaviour
    {
        [SerializeField] private TMP_Text accountName;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private UnityEngine.UI.Button logoutButton;

        private ClientGameFlow flow;
        private LobbyClient lobby;
        private ClientRooms rooms;
        private LobbyRoomListView roomList;
        private RoomView roomView;
        private Func<UniTask> returnToLogin;
        private Func<string> battleFeedback;
        private Func<bool> canCancelBattleLoading;
        private Func<UniTask> cancelBattleLoading;
        private CancellationTokenSource bindingLifetime;
        private bool busy;

        private void Start()
        {
            // 单独从大厅场景启动时，仍经过启动页与登录流程。
            if (flow == null && ClientBootstrap.Instance == null)
                SceneManager.LoadSceneAsync(SceneUtility.GetBuildIndexByScenePath(ClientContent.BootScenePath));
        }

        public void Bind(ClientGameFlow gameFlow, LobbyClient lobbyClient, ClientRooms clientRooms,
            Func<UniTask> returnToLogin, Func<string> battleFeedback, Func<bool> canCancelBattleLoading,
            Func<UniTask> cancelBattleLoading)
        {
            if (gameFlow == null) throw new ArgumentNullException(nameof(gameFlow));
            if (lobbyClient == null) throw new ArgumentNullException(nameof(lobbyClient));
            if (clientRooms == null) throw new ArgumentNullException(nameof(clientRooms));
            if (returnToLogin == null) throw new ArgumentNullException(nameof(returnToLogin));
            if (battleFeedback == null) throw new ArgumentNullException(nameof(battleFeedback));
            if (canCancelBattleLoading == null) throw new ArgumentNullException(nameof(canCancelBattleLoading));
            if (cancelBattleLoading == null) throw new ArgumentNullException(nameof(cancelBattleLoading));
            var list = GetComponent<LobbyRoomListView>();
            var detail = GetComponent<RoomView>();
            if (accountName == null || logoutButton == null || list == null || detail == null)
                throw new InvalidOperationException("大厅必须绑定账号、退出按钮、房间列表与房内界面。");
            if (lobbyClient.Session == null) throw new InvalidOperationException("进入大厅前必须登录。");
            if (ReferenceEquals(flow, gameFlow) && ReferenceEquals(lobby, lobbyClient)) return;

            Unbind();
            flow = gameFlow;
            lobby = lobbyClient;
            rooms = clientRooms;
            roomList = list;
            roomView = detail;
            this.returnToLogin = returnToLogin;
            this.battleFeedback = battleFeedback;
            this.canCancelBattleLoading = canCancelBattleLoading;
            this.cancelBattleLoading = cancelBattleLoading;
            bindingLifetime = new CancellationTokenSource();
            flow.StageChanged += OnStageChanged;
            logoutButton.onClick.AddListener(Logout);
            rooms.Changed += Refresh;
            roomList.CreateRequested += Create;
            roomList.JoinRequested += Join;
            roomList.RefreshRequested += RefreshRooms;
            roomView.ReadyRequested += Ready;
            roomView.StartRequested += StartBattle;
            roomView.StopRequested += StopBattle;
            roomView.LeaveRequested += Leave;
            accountName.text = lobby.Session.username;
            Refresh();
        }

        public void Unbind()
        {
            if (flow == null) return;
            bindingLifetime.Cancel();
            bindingLifetime.Dispose();
            flow.StageChanged -= OnStageChanged;
            if (logoutButton != null) logoutButton.onClick.RemoveListener(Logout);
            rooms.Changed -= Refresh;
            if (roomList != null)
            {
                roomList.CreateRequested -= Create;
                roomList.JoinRequested -= Join;
                roomList.RefreshRequested -= RefreshRooms;
            }
            if (roomView != null)
            {
                roomView.ReadyRequested -= Ready;
                roomView.StartRequested -= StartBattle;
                roomView.StopRequested -= StopBattle;
                roomView.LeaveRequested -= Leave;
            }
            flow = null;
            lobby = null;
            rooms = null;
            roomList = null;
            roomView = null;
            returnToLogin = null;
            battleFeedback = null;
            canCancelBattleLoading = null;
            cancelBattleLoading = null;
            busy = false;
            if (logoutButton != null) logoutButton.interactable = false;
        }

        private void OnStageChanged(ClientStage previous, ClientStage current) => Refresh();
        private void Refresh()
        {
            LobbyRoom current = rooms.Current;
            bool signedOut = lobby.Session == null;
            bool available = !signedOut && rooms.IsActive && (flow.Stage == ClientStage.Lobby || flow.Stage == ClientStage.Room);
            bool locked = busy || rooms.IsBusy || !available;
            bool loading = flow.Stage == ClientStage.BattleLoading;
            long accountId = lobby.Session?.accountId ?? 0;
            logoutButton.gameObject.SetActive(current == null);
            logoutButton.interactable = current == null && (signedOut ? !busy : !locked);
            if (signedOut) roomList.CancelCreate();
            roomList.Render(current == null ? rooms.List : null, locked, rooms.Feedback);
            roomView.Render(current, accountId, locked,
                available && !rooms.IsStopping && current != null && current.state != "waiting"
                    && current.hostAccountId == accountId,
                loading ? battleFeedback() : rooms.Feedback,
                loading ? canCancelBattleLoading() : available && !busy && rooms.CanLeave);
        }

        private void Create(string name, int maxPlayers) => rooms.CreateAsync(name, maxPlayers).Forget();
        private void Join(string roomId) => rooms.JoinAsync(roomId).Forget();
        private void RefreshRooms() => rooms.RefreshAsync().Forget();
        private void Ready() => rooms.ReadyAsync().Forget();
        private void Leave()
        {
            if (flow.Stage == ClientStage.BattleLoading)
                cancelBattleLoading().Forget();
            else rooms.LeaveAsync().Forget();
        }
        private void StartBattle() => rooms.StartAsync().Forget();
        private void StopBattle() => rooms.StopAsync().Forget();
        private void Logout() => LogoutAsync().Forget();

        private async UniTask LogoutAsync()
        {
            if (flow == null || busy) return;
            bool signedIn = lobby.Session != null;
            if (signedIn && (flow.Stage != ClientStage.Lobby || !rooms.IsActive || rooms.IsBusy || rooms.Current != null)) return;
            CancellationToken token = bindingLifetime.Token;
            busy = true;
            try
            {
                if (signedIn)
                {
                    rooms.Deactivate();
                    rooms.ShowMessage("正在退出登录…");
                    try { await lobby.LogoutAsync(token); }
                    catch (LobbyApiException error) when (error.StatusCode == 401)
                    {
                        // 会话已失效，与注销成功共用返回登录的流程。
                    }
                }
                else Refresh();
                token.ThrowIfCancellationRequested();
                await returnToLogin();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                if (error is LobbyApiException apiError)
                    rooms.ShowMessage(apiError.Message);
                else
                {
                    rooms.ShowMessage("暂时无法完成操作，请稍后重试。");
                    Debug.LogError("退出登录异常：" + error.GetType().Name, this);
                }
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    busy = false;
                    if (lobby.Session != null) rooms.Activate(rooms.Feedback);
                    Refresh();
                }
            }
        }

        private void OnDestroy() => Unbind();
    }
}
