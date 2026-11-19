namespace Zelda.Client
{
    /// <summary>客户端业务流程；战斗运行生命周期仍由 Root.Game 管理。</summary>
    public enum ClientStage
    {
        Boot,
        HotUpdate,
        Login,
        Lobby,
        Room,
        BattleLoading,
        Battle,
        Settlement,
        Returning
    }
}
