using System.IO;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Components
{
    /// <summary>保存逻辑位置与面朝方向，不依赖 Unity Transform。</summary>
    [ActorComponent("位置与朝向", Description = "保存逻辑位置与面朝方向。")]
    public class TransformComponent : GameCompBase, IStateComp
    {
        public FixVector3 Position { get; set; } = FixVector3.Zero;

        /// <summary>完整三维逻辑旋转，默认无旋转；停止后保留，不保存模型的插值结果。</summary>
        public FixQuaternion Rotation { get; set; } = FixQuaternion.Identity;

        public FixVector3 Forward => Rotation.Rotate(new FixVector3(Fix64.Zero, Fix64.Zero, Fix64.One));

        public void WriteState(BinaryWriter writer)
        {
            writer.Write(Position.X.RawValue);
            writer.Write(Position.Y.RawValue);
            writer.Write(Position.Z.RawValue);
            writer.Write(Rotation.X.RawValue);
            writer.Write(Rotation.Y.RawValue);
            writer.Write(Rotation.Z.RawValue);
            writer.Write(Rotation.W.RawValue);
        }

        public void ReadState(BinaryReader reader)
        {
            Position = new FixVector3(Fix64.FromRaw(reader.ReadInt64()),
                Fix64.FromRaw(reader.ReadInt64()), Fix64.FromRaw(reader.ReadInt64()));
            Rotation = new FixQuaternion(Fix64.FromRaw(reader.ReadInt64()), Fix64.FromRaw(reader.ReadInt64()),
                Fix64.FromRaw(reader.ReadInt64()), Fix64.FromRaw(reader.ReadInt64()));
        }
    }
}
