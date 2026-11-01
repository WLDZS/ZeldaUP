using System.IO;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Components
{
    /// <summary>持有玩家参数和移动状态，供玩家行为与表现读取。</summary>
    [ActorComp("玩家", Description = "保存玩家配置和停止、行走、跑步状态。")]
    public class PlayerComp : GameCompBase, IConfigurableComp, IStateComp
    {
        public Fix64 WalkSpeed { get; private set; }
        public Fix64 RunSpeed { get; private set; }
        public Fix64 Acceleration { get; private set; }
        public Fix64 Braking { get; private set; }
        public Fix64 ReversalAcceleration { get; private set; }
        public Fix64 Gravity { get; private set; }
        public Fix64 JumpSpeed { get; private set; }
        public Fix64 TerminalFallSpeed { get; private set; }

        /// <summary>由确认输入的逻辑模拟更新；本地按键采集不会直接修改它。</summary>
        public PlayerMoveState MoveState { get; internal set; } = PlayerMoveState.Idle;

        public override void Init(ActorBase actor)
        {
            MoveState = PlayerMoveState.Idle;
        }

        public void ApplyConfig(CompConfig config)
        {
            var movement = (config.Player ?? new PlayerConfig()).Movement;
            movement.Validate();
            WalkSpeed = Fix64.FromRaw(movement.WalkSpeedRaw);
            RunSpeed = Fix64.FromRaw(movement.RunSpeedRaw);
            Acceleration = Fix64.FromRaw(movement.AccelerationRaw);
            Braking = Fix64.FromRaw(movement.BrakingRaw);
            ReversalAcceleration = Fix64.FromRaw(movement.ReversalAccelerationRaw);
            Gravity = Fix64.FromRaw(movement.GravityRaw);
            JumpSpeed = Fix64.Sqrt(Fix64.FromInt(2) * Gravity * Fix64.FromRaw(movement.JumpHeightRaw));
            TerminalFallSpeed = Fix64.FromRaw(movement.TerminalFallSpeedRaw);
        }
        public void WriteState(BinaryWriter writer) => writer.Write((byte)MoveState);

        public void ReadState(BinaryReader reader)
        {
            byte state = reader.ReadByte();
            if (state > (byte)PlayerMoveState.Run) throw new InvalidDataException("未知玩家移动状态。");
            MoveState = (PlayerMoveState)state;
        }
    }
}
