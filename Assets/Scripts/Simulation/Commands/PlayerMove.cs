using Zelda.Simulation.Math;

namespace Zelda.Simulation.Commands
{
    /// <summary>服务器确认的世界水平面定点方向与跑步按键；方向分量在 [-1, 1] 内，0/0 表示松键刹车。</summary>
    public readonly struct PlayerMove
    {
        public readonly long PlayerId;
        public readonly Fix64 MoveX;
        public readonly Fix64 MoveZ;
        public readonly bool RunPressed;
        public readonly long JumpSequence;

        public PlayerMove(long playerId, Fix64 moveX, Fix64 moveZ, bool runPressed = false, long jumpSequence = 0)
        {
            PlayerId = playerId;
            MoveX = moveX;
            MoveZ = moveZ;
            RunPressed = runPressed;
            JumpSequence = jumpSequence;
        }
    }
}
