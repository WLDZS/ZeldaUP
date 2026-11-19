#nullable enable

using System;
using Zelda.Core;

namespace Zelda.Client
{
    /// <summary>客户端业务阶段；场景加载与账号会话由客户端入口协调。</summary>
    public sealed class ClientGameFlow : IDisposable
    {
        private readonly StateMachine<ClientStage> machine = new StateMachine<ClientStage>(ClientStage.Boot);

        public ClientStage Stage => machine.CurrentState;
        public event Action<ClientStage, ClientStage>? StageChanged
        {
            add => machine.StateChanged += value;
            remove => machine.StateChanged -= value;
        }

        public void CompleteBoot() => ChangeStage(ClientStage.Boot, ClientStage.HotUpdate);

        public void CompleteHotUpdate() => ChangeStage(ClientStage.HotUpdate, ClientStage.Login);

        public void EnterLobby() => ChangeStage(ClientStage.Login, ClientStage.Lobby);

        public void EnterRoom() => ChangeStage(ClientStage.Lobby, ClientStage.Room);

        public void LeaveRoom() => ChangeStage(ClientStage.Room, ClientStage.Lobby);

        public void BeginBattleLoading() => ChangeStage(ClientStage.Room, ClientStage.BattleLoading);

        public void EnterBattle() => ChangeStage(ClientStage.BattleLoading, ClientStage.Battle);

        public void EnterSettlement() => ChangeStage(ClientStage.Battle, ClientStage.Settlement);

        public void BeginReturning()
        {
            if (Stage != ClientStage.BattleLoading && Stage != ClientStage.Battle && Stage != ClientStage.Settlement
                && Stage != ClientStage.Returning)
                throw new InvalidOperationException($"当前客户端阶段为 {Stage}，不能返回房间。");
            machine.Transition(ClientStage.Returning);
        }

        public void CompleteReturning(bool hasRoom) =>
            ChangeStage(ClientStage.Returning, hasRoom ? ClientStage.Room : ClientStage.Lobby);

        public void ReturnToLogin()
        {
            if (Stage != ClientStage.Lobby && Stage != ClientStage.Room && Stage != ClientStage.Returning
                && Stage != ClientStage.Login)
                throw new InvalidOperationException($"当前客户端阶段为 {Stage}，不能返回登录。");
            machine.Transition(ClientStage.Login);
        }

        private void ChangeStage(ClientStage expected, ClientStage next)
        {
            if (Stage != expected && Stage != next)
                throw new InvalidOperationException($"当前客户端阶段为 {Stage}，不能进入 {next}。");
            machine.Transition(next);
        }

        public void Dispose() => machine.Terminate(Stage);
    }
}
