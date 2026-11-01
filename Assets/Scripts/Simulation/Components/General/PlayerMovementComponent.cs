using System.IO;
#nullable enable
using Zelda.Simulation.Actors;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Components
{
    /// <summary>读取当前帧的模拟输入，统一执行权威、预测与回放的走跑和加减速。</summary>
    [ActorComponent("玩家移动", Description = "读取玩家组件的移动参数，根据输入模拟走跑与加减速。",
        Dependencies = new[] { typeof(PlayerComponent), typeof(TransformComponent), typeof(InputBlackboardComponent) })]
    public class PlayerMovementComponent : GameCompBase, IStateComp, ISimulatedComp
    {
        private PlayerComponent _player = null!;
        private TransformComponent _transform = null!;
        private InputBlackboardComponent _input = null!;
        private CharacterControllerComponent? _controller;

        /// <summary>当前逻辑速度，下一帧继续使用；中途加入时从快照恢复。</summary>
        public FixVector3 Velocity { get; set; } = FixVector3.Zero;

        public override void Init(ActorBase actor)
        {
            Velocity = FixVector3.Zero;
        }

        public override void PostInit(ActorBase actor)
        {
            // 工厂已检查必需组件，全部 Init 完成后在这里缓存引用。
            _player = actor.Components.Get<PlayerComponent>()!;
            _transform = actor.Components.Get<TransformComponent>()!;
            _input = actor.Components.Get<InputBlackboardComponent>()!;
            _controller = actor.Components.Get<CharacterControllerComponent>();
        }

        public void Simulate(Fix64 deltaTime)
        {
            bool hasMove = _input.MoveX != Fix64.Zero || _input.MoveZ != Fix64.Zero;
            if (hasMove)
                _player.MoveState = _input.RunPressed ? PlayerMoveState.Run : PlayerMoveState.Walk;

            // 输入已是世界水平面方向；定点归一化后再乘速度，两端不读取摄像机。
            var direction = new FixVector3(_input.MoveX, Fix64.Zero, _input.MoveZ).Normalized;
            Fix64 targetSpeed = !hasMove ? Fix64.Zero
                : (_player.MoveState == PlayerMoveState.Run ? _player.RunSpeed : _player.WalkSpeed);
            FixVector3 targetVelocity = direction * targetSpeed;

            // 与旧移动测试一致：反向优先，其次刹车，否则使用普通加速度。
            var horizontalVelocity = new FixVector3(Velocity.X, Fix64.Zero, Velocity.Z);
            bool reversing = horizontalVelocity.LengthSquared > Fix64.FromRatio(1, 100)
                && FixVector3.Dot(horizontalVelocity, targetVelocity) < Fix64.Zero;
            Fix64 response = reversing ? _player.ReversalAcceleration
                : targetSpeed < horizontalVelocity.Length ? _player.Braking : _player.Acceleration;
            horizontalVelocity = FixVector3.MoveTowards(horizontalVelocity, targetVelocity, response * deltaTime);
            if (_controller == null)
            {
                Velocity = horizontalVelocity;
                _transform.Position += Velocity * deltaTime;
            }
            else
            {
                Fix64 vertical = Velocity.Y - _player.Gravity * deltaTime;
                if (vertical < -_player.TerminalFallSpeed) vertical = -_player.TerminalFallSpeed;
                _controller.Move(new FixVector3(horizontalVelocity.X, vertical, horizontalVelocity.Z) * deltaTime);
                var result = _controller.LastMove;
                // 解重叠和贴地位移不反馈为落地/跳跃速度。
                FixVector3 actual = (result.Displacement - result.Recovery) / deltaTime;
                if ((result.IsGrounded && vertical < Fix64.Zero)
                    || ((result.Flags & CharacterCollisionFlags.Above) != 0 && vertical > Fix64.Zero)) vertical = Fix64.Zero;
                Velocity = new FixVector3(actual.X, vertical, actual.Z);
            }

            var facing = new FixVector3(Velocity.X, Fix64.Zero, Velocity.Z);
            if (facing.X != Fix64.Zero || facing.Z != Fix64.Zero)
                _transform.Rotation = FixQuaternion.LookRotation(facing);

            // 松键只把目标速度降为零；真正停下后才更新为停止状态。
            if (Velocity.X == Fix64.Zero && Velocity.Z == Fix64.Zero)
                _player.MoveState = PlayerMoveState.Idle;
        }
        public void WriteState(BinaryWriter writer)
        {
            writer.Write(Velocity.X.RawValue);
            writer.Write(Velocity.Y.RawValue);
            writer.Write(Velocity.Z.RawValue);
        }

        public void ReadState(BinaryReader reader)
        {
            Velocity = new FixVector3(Fix64.FromRaw(reader.ReadInt64()),
                Fix64.FromRaw(reader.ReadInt64()), Fix64.FromRaw(reader.ReadInt64()));
        }
    }
}
