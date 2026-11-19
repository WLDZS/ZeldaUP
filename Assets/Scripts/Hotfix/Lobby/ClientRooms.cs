using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Zelda.Client
{
    /// <summary>外围房间的当前状态、串行操作与轮询；生命周期归常驻客户端入口。</summary>
    public sealed class ClientRooms : IDisposable
    {
        private readonly LobbyClient lobby;
        private readonly SemaphoreSlim requests = new SemaphoreSlim(1, 1);
        private CancellationTokenSource activeLifetime;
        private bool pollFailed;
        private bool commandBusy;
        private bool startPending;

        public LobbyRoomSummary[] List { get; private set; } = Array.Empty<LobbyRoomSummary>();
        public LobbyRoom Current { get; private set; }
        public bool IsBusy => commandBusy || startPending || IsStopping;
        public bool IsActive => activeLifetime != null;
        public bool CanLeave => IsActive && Current != null && !commandBusy && !IsStopping;
        public bool IsStopping { get; private set; }
        public string Feedback { get; private set; } = string.Empty;
        public event Action Changed;

        public ClientRooms(LobbyClient lobby) => this.lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));

        public void Activate(string message = "")
        {
            Deactivate();
            Feedback = message;
            pollFailed = false;
            activeLifetime = new CancellationTokenSource();
            PollAsync(activeLifetime.Token).Forget();
        }

        public void Deactivate()
        {
            activeLifetime?.Cancel();
            activeLifetime?.Dispose();
            activeLifetime = null;
            commandBusy = startPending = IsStopping = false;
        }

        public void Clear()
        {
            Deactivate();
            Current = null;
            List = Array.Empty<LobbyRoomSummary>();
            Feedback = string.Empty;
        }

        public UniTask CreateAsync(string name, int maxPlayers = LobbyClient.BattleRoyaleMaxPlayers) => OperateAsync(async token =>
        {
            LobbyRoom room = await lobby.CreateRoomAsync(name, maxPlayers, token);
            token.ThrowIfCancellationRequested();
            Current = room;
        });

        public UniTask JoinAsync(string roomId) => OperateAsync(async token =>
        {
            LobbyRoom room = await lobby.JoinRoomAsync(roomId, token);
            token.ThrowIfCancellationRequested();
            Current = room;
        });

        public UniTask ReadyAsync()
        {
            LobbyRoom room = Current;
            if (room == null || lobby.Session == null) return UniTask.CompletedTask;
            long accountId = lobby.Session.accountId;
            return OperateAsync(async token =>
            {
                // 等待读取锁期间，其他会话可能已退房；请求仍指向点击时的房间，由服务端裁定。
                LobbyRoomMember self = Array.Find(room.members, member => member.accountId == accountId);
                LobbyRoom updated = await lobby.SetReadyAsync(room.roomId, !self.isReady, token);
                token.ThrowIfCancellationRequested();
                Current = updated;
            });
        }

        public UniTask LeaveAsync()
        {
            LobbyRoom room = Current;
            if (room == null) return UniTask.CompletedTask;
            return OperateAsync(async token =>
            {
                await lobby.LeaveRoomAsync(room.roomId, token);
                token.ThrowIfCancellationRequested();
                Current = null;
            }, allowDuringStart: true);
        }

        public UniTask StartAsync() => BattleOperationAsync(stop: false);

        public UniTask StopAsync() => BattleOperationAsync(stop: true);

        public UniTask RefreshAsync() => OperateAsync(_ => UniTask.CompletedTask, mutation: false);

        public async UniTask RestoreAsync(CancellationToken token)
        {
            await requests.WaitAsync(token);
            try { await FetchAsync(token); }
            finally { requests.Release(); }
        }

        public void ShowMessage(string message)
        {
            Feedback = message;
            Changed?.Invoke();
        }

        private async UniTask OperateAsync(Func<CancellationToken, UniTask> operation, bool mutation = true,
            bool allowDuringStart = false)
        {
            if (activeLifetime == null || (allowDuringStart ? !CanLeave : IsBusy)) return;
            CancellationToken token = activeLifetime.Token;
            commandBusy = true;
            Feedback = string.Empty;
            Changed?.Invoke();
            bool entered = false;
            try
            {
                await requests.WaitAsync(token);
                entered = true;
                token.ThrowIfCancellationRequested();
                await operation(token);
                await FetchAsync(token);
                pollFailed = false;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (LobbyApiException error)
            {
                if (token.IsCancellationRequested) return;
                Feedback = error.Message;
                // 请求超时不撤销服务器操作。只重新读取归属，绝不自动重放创建或开始。
                if (mutation && entered && error.StatusCode != 401)
                {
                    try { await FetchAsync(token); }
                    catch (LobbyApiException) { }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                }
            }
            finally
            {
                if (entered) requests.Release();
                if (!token.IsCancellationRequested)
                {
                    commandBusy = false;
                    Changed?.Invoke();
                }
            }
        }

        private async UniTask BattleOperationAsync(bool stop)
        {
            if (activeLifetime == null || Current == null || lobby.Session == null
                || Current.hostAccountId != lobby.Session.accountId
                || !stop && Current.members.Length < LobbyClient.BattleRoyaleMinPlayers
                || (stop ? IsStopping || commandBusy || Current.state == "waiting" : IsBusy || Current.state != "waiting")) return;
            CancellationToken token = activeLifetime.Token;
            string roomId = Current.roomId;
            if (stop) IsStopping = true;
            else startPending = true;
            Feedback = stop ? "正在结束本场…" : "正在分配战斗服务器…";
            Changed?.Invoke();
            try
            {
                // 开局等待不占读取锁，轮询仍能显示 starting，房主也能同时取消启动。
                if (stop) await lobby.StopRoomAsync(roomId, token);
                else await lobby.StartRoomAsync(roomId, token);
                if (!token.IsCancellationRequested) Feedback = string.Empty;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (LobbyApiException error)
            {
                if (!token.IsCancellationRequested) Feedback = error.Message;
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    // 无论成功、超时还是取消，均以服务器当前房间状态为准。
                    await ReadLatestAsync(token);
                    if (!token.IsCancellationRequested)
                    {
                        if (stop) IsStopping = false;
                        else startPending = false;
                        Changed?.Invoke();
                    }
                }
            }
        }

        private async UniTask ReadLatestAsync(CancellationToken token)
        {
            bool entered = false;
            try
            {
                await requests.WaitAsync(token);
                entered = true;
                await FetchAsync(token);
            }
            catch (LobbyApiException error) { if (!token.IsCancellationRequested) Feedback = error.Message; }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally { if (entered) requests.Release(); }
        }

        private async UniTask PollAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await requests.WaitAsync(token);
                    try
                    {
                        await FetchAsync(token);
                        if (pollFailed) Feedback = string.Empty;
                        pollFailed = false;
                    }
                    catch (LobbyApiException error)
                    {
                        if (token.IsCancellationRequested) return;
                        Feedback = error.Message;
                        pollFailed = true;
                    }
                    finally { requests.Release(); }

                    token.ThrowIfCancellationRequested();
                    Changed?.Invoke();
                    // 失效会话交由入口返回登录，不再不断发送无效请求。
                    if (lobby.Session == null) return;
                    await UniTask.Delay(TimeSpan.FromSeconds(2), ignoreTimeScale: true, cancellationToken: token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }

        private async UniTask FetchAsync(CancellationToken token)
        {
            LobbyRoom current = await lobby.GetMyRoomAsync(token);
            LobbyRoomSummary[] list = current == null ? await lobby.ListRoomsAsync(token) : List;
            token.ThrowIfCancellationRequested();
            Current = current;
            List = list;
        }

        public void Dispose()
        {
            Deactivate();
            // 已取消但尚未续行的请求仍需 Release，故不在这里销毁信号量。
            Changed = null;
        }
    }
}
