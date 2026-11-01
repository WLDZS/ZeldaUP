namespace Zelda.Simulation.Components
{
    /// <summary>玩家当前的移动状态；松键减速时保留走跑状态，速度归零后进入 Idle。</summary>
    public enum PlayerMoveState : byte
    {
        Idle = 0,
        Walk = 1,
        Run = 2
    }
}
