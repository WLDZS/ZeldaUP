using System.IO;
#nullable enable
using Zelda.Simulation.Actors;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Components
{
    /// <summary>根据速度推进逻辑位置，不依赖 Unity 或网络输入。</summary>
    [ActorComponent("移动", Description = "根据速度推进位置；依赖位置组件。",
        Dependencies = new[] { typeof(TransformComponent) })]
    public class MovementComponent : GameCompBase, IStateComp, ISimulatedComp, IConfigurableComp
    {
        private TransformComponent _transform = null!;

        /// <summary>移动速率（米/秒）；由 Actor 工厂在初始化前写入。</summary>
        public Fix64 Speed { get; private set; } = Fix64.FromRaw(MovementComponentConfig.DefaultSpeedRaw);

        public void ApplyConfig(ComponentConfig config)
        {
            Speed = (config.Movement ?? new MovementComponentConfig()).GetSpeed();
        }

        /// <summary>世界空间中的速度，各分量表示每秒移动的逻辑距离。</summary>
        public FixVector3 Velocity { get; set; } = FixVector3.Zero;

        /// <summary>以配置速度设置世界空间移动方向；调用方提供单位方向，零向量表示停止。</summary>
        public void SetMoveDirection(FixVector3 direction)
        {
            Velocity = direction * Speed;
        }

        /// <summary>全部组件 Init 完成后，缓存同一个 Actor 的位置组件。</summary>
        public override void PostInit(ActorBase actor)
        {
            _transform = actor.Components.Get<TransformComponent>()!;
        }

        /// <summary>每个逻辑帧调用一次，deltaTime 使用固定逻辑步长。</summary>
        public void Simulate(Fix64 deltaTime)
        {
            _transform.Position += Velocity * deltaTime;
            if (Velocity.X != Fix64.Zero || Velocity.Y != Fix64.Zero || Velocity.Z != Fix64.Zero)
                _transform.Rotation = FixQuaternion.LookRotation(Velocity);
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
