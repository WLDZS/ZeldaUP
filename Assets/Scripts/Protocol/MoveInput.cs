using Zelda.Simulation.Math;

namespace Zelda.Protocol
{
    /// <summary>指定目标帧的本地输入；Sequence 递增，MoveX/Z 是 [-1, 1] 内的世界水平面定点方向分量。</summary>
    public readonly struct MoveInput
    {
        public readonly long Sequence;
        public readonly long TargetFrame;
        public readonly Fix64 MoveX;
        public readonly Fix64 MoveZ;
        public readonly bool RunPressed;
        public readonly long JumpSequence;
        public MoveInput(long sequence, long targetFrame, Fix64 moveX, Fix64 moveZ, bool runPressed = false, long jumpSequence = 0)
        { Sequence = sequence; TargetFrame = targetFrame; MoveX = moveX; MoveZ = moveZ; RunPressed = runPressed; JumpSequence = jumpSequence; }
    }
}
