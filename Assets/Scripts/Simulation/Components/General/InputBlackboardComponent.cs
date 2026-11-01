using System.IO;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Components
{
    /// <summary>保存所属 Actor 的移动输入，不读取设备，也不执行移动。</summary>
    [ActorComponent("输入黑板", Description = "保存这个 Actor 的移动输入。")]
    public class InputBlackboardComponent : GameCompBase, IStateComp
    {
        /// <summary>当前逻辑帧采用的世界 X 定点方向，范围 [-1, 1]；可来自权威命令或客户端预测。</summary>
        public Fix64 MoveX { get; private set; }

        /// <summary>当前逻辑帧采用的世界 Z 定点方向，范围 [-1, 1]；X/Z 都为 0 表示停止输入。</summary>
        public Fix64 MoveZ { get; private set; }

        /// <summary>当前逻辑帧采用的跑步意图；玩家移动状态保存在 PlayerComponent。</summary>
        public bool RunPressed { get; private set; }

        /// <summary>本地采集并转换到世界水平面的待上报方向；不参与模拟，也不进入世界快照。</summary>
        public Fix64 LocalMoveX { get; private set; }
        public Fix64 LocalMoveZ { get; private set; }
        public bool LocalRunPressed { get; private set; }

        public void SetLocalMove(Fix64 x, Fix64 z, bool runPressed = false)
        {
            LocalMoveX = x;
            LocalMoveZ = z;
            LocalRunPressed = runPressed;
        }

        public override void Init(ActorBase actor)
        {
            Clear();
        }

        public void SetMove(Fix64 moveX, Fix64 moveZ, bool runPressed = false)
        {
            MoveX = moveX;
            MoveZ = moveZ;
            RunPressed = runPressed;
        }

        public void Clear()
        {
            SetMove(Fix64.Zero, Fix64.Zero);
            SetLocalMove(Fix64.Zero, Fix64.Zero);
        }
        public void WriteState(BinaryWriter writer)
        {
            writer.Write(MoveX.RawValue);
            writer.Write(MoveZ.RawValue);
            writer.Write(RunPressed);
        }

        public void ReadState(BinaryReader reader)
        {
            Fix64 x = Fix64.FromRaw(reader.ReadInt64()), z = Fix64.FromRaw(reader.ReadInt64());
            if (x < -Fix64.One || x > Fix64.One || z < -Fix64.One || z > Fix64.One)
                throw new InvalidDataException("输入方向超出范围。");
            SetMove(x, z, reader.ReadBoolean());
        }
    }
}
