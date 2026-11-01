using System.IO;
#nullable enable
using Zelda.Simulation.Actors;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Components
{
    /// <summary>读取当前帧的模拟输入，统一执行权威、预测与回放的走跑和加减速。</summary>
    [ActorComp("玩家移动", Description = "读取玩家组件的移动参数，根据输入模拟走跑与加减速。",
        Dependencies = new[] { typeof(PlayerComp), typeof(TransformComp), typeof(InputStateComp) })]
    public class PlayerMoveComp : GameCompBase, IStateComp, ISimulatedComp
    {
        private PlayerComp _player = null!;
        private TransformComp _transform = null!;
        private InputStateComp _input = null!;
        private CharacterControllerComp? _controller;
        private long lastJumpSequence;
        public bool IsGrounded => _controller?.IsGrounded ?? true;

        /// <summary>当前逻辑速度，下一帧继续使用；中途加入时从快照恢复。</summary>
        public FixVector3 Velocity { get; set; } = FixVector3.Zero;

        public override void Init(ActorBase actor)
        {
            Velocity = FixVector3.Zero;
            lastJumpSequence = 0;
        }

        public override void PostInit(ActorBase actor)
        {
            // 工厂已检查必需组件，全部 Init 完成后在这里缓存引用。
            _player = actor.Components.Get<PlayerComp>()!;
            _transform = actor.Components.Get<TransformComp>()!;
            _input = actor.Components.Get<InputStateComp>()!;
            _controller = actor.Components.Get<CharacterControllerComp>();
        }

        public void Simulate(Fix64 deltaTime)
        {
            bool jumpRequested = _input.JumpSequence > lastJumpSequence;
            if (jumpRequested) lastJumpSequence = _input.JumpSequence;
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
                Fix64 vertical = jumpRequested && _controller.IsGrounded ? _player.JumpSpeed : Velocity.Y;
                // 接地时由控制器探地与贴地；避免向下位移在台阶棱边投影后阻碍前进。
                vertical = _controller.IsGrounded && vertical <= Fix64.Zero
                    ? Fix64.Zero : vertical - _player.Gravity * deltaTime;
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
            writer.Write(lastJumpSequence);
        }

        public void ReadState(BinaryReader reader)
        {
            Velocity = new FixVector3(Fix64.FromRaw(reader.ReadInt64()),
                Fix64.FromRaw(reader.ReadInt64()), Fix64.FromRaw(reader.ReadInt64()));
            lastJumpSequence = reader.ReadInt64();
            if (lastJumpSequence < 0) throw new InvalidDataException("跳跃序号不能为负。");
        }
    }
}
