using System;
using System.IO;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Components
{
    [ActorComponent("胶囊角色控制器", Description = "通过 Move(本帧位移) 扫掠静态盒子、滑墙、上台阶并检测地面；重力由移动逻辑提供。",
        Dependencies = new[] { typeof(TransformComponent), typeof(CapsuleColliderComponent) })]
    public sealed class CharacterControllerComponent : GameCompBase, IConfigurableComp, IStateComp
#if ZELDA_CLIENT
        , IPhysicsDebugDrawable
#endif
    {
        private ActorBase actor = null!;
        private TransformComponent transform = null!;
        private CapsuleColliderComponent capsule = null!;
        private CharacterControllerConfig config = new CharacterControllerConfig();
        public CharacterMoveResult LastMove { get; private set; }
        public bool IsGrounded => LastMove.IsGrounded;
        public CharacterControllerConfig Configuration => config.Clone();

        public void ApplyConfig(ComponentConfig component)
        {
            CharacterControllerConfig value = (component.CharacterController ?? new CharacterControllerConfig()).Clone();
            value.Validate(); config = value;
        }
        public override void Init(ActorBase owner)
        {
            if (owner.World == null) throw new ArgumentException("角色控制器必须在模拟世界中创建。");
        }
        public override void PostInit(ActorBase owner)
        {
            actor = owner;
            transform = owner.Components.Get<TransformComponent>()!;
            capsule = owner.Components.Get<CapsuleColliderComponent>()!;
        }

        public CharacterCollisionFlags Move(FixVector3 displacement)
        {
            LastMove = actor.World!.Physics.Move(actor.Id, capsule.Shape, displacement, config, IsGrounded);
            transform.Position += LastMove.Displacement;
            return LastMove.Flags;
        }

#if ZELDA_CLIENT
        public void OnDraw(IPhysicsDebugDraw draw)
        {
            draw.Capsule(capsule.Shape.Inflated(config.SkinWidth), IsGrounded ? 0x48E89499u : 0xFF9D4899u);
            FixVector3 feet = capsule.Shape.Center - PhysicsMath.Up * (capsule.Shape.Height * Fix64.Half);
            draw.Line(feet, feet - PhysicsMath.Up * config.GroundProbeDistance, 0x55FF88FF);
            if (IsGrounded) draw.Line(feet, feet + LastMove.GroundNormal * Fix64.Half, 0x55FF88FF);
            draw.Line(transform.Position - LastMove.Displacement, transform.Position, 0xFFFFFFFF);
        }
#endif

        public void WriteState(BinaryWriter writer)
        {
            config.Write(writer);
            WriteVector(writer, LastMove.Displacement); WriteVector(writer, LastMove.Recovery); WriteVector(writer, LastMove.GroundNormal);
            writer.Write((byte)LastMove.Flags); writer.Write(LastMove.GroundActorId);
            writer.Write(LastMove.IsGrounded); writer.Write(LastMove.IterationLimit);
        }
        public void ReadState(BinaryReader reader)
        {
            config = CharacterControllerConfig.Read(reader);
            FixVector3 displacement = ReadVector(reader), recovery = ReadVector(reader), normal = ReadVector(reader);
            byte flags = reader.ReadByte();
            if (flags > 7) throw new InvalidDataException("未知角色碰撞标记。");
            LastMove = new CharacterMoveResult(displacement, recovery, normal, (CharacterCollisionFlags)flags,
                reader.ReadInt64(), reader.ReadBoolean(), reader.ReadBoolean());
        }
        private static void WriteVector(BinaryWriter writer, FixVector3 v)
        { writer.Write(v.X.RawValue); writer.Write(v.Y.RawValue); writer.Write(v.Z.RawValue); }
        private static FixVector3 ReadVector(BinaryReader reader) => new FixVector3(Fix64.FromRaw(reader.ReadInt64()),
            Fix64.FromRaw(reader.ReadInt64()), Fix64.FromRaw(reader.ReadInt64()));
    }
}
