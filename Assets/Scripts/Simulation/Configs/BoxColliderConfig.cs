using System;
using System.IO;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Configs
{
    [Serializable]
    public sealed class BoxColliderConfig
    {
        public bool Enabled = true;
        public int Layer;
        public long CenterXRaw, CenterYRaw, CenterZRaw;
        public long SizeXRaw = Fix64.Scale, SizeYRaw = Fix64.Scale, SizeZRaw = Fix64.Scale;
        public long RotationXRaw, RotationYRaw, RotationZRaw, RotationWRaw = Fix64.Scale;
        public BoxColliderConfig Clone() => (BoxColliderConfig)MemberwiseClone();

        public void Validate()
        {
            if (SizeXRaw <= 0 || SizeYRaw <= 0 || SizeZRaw <= 0 || Layer < 0 || Layer > 31)
                throw new ArgumentException("Box 尺寸必须大于零，碰撞层必须在 0 到 31 之间。");
            _ = Rotation.Normalized;
        }

        private FixQuaternion Rotation => new FixQuaternion(Fix64.FromRaw(RotationXRaw), Fix64.FromRaw(RotationYRaw),
            Fix64.FromRaw(RotationZRaw), Fix64.FromRaw(RotationWRaw));

        public BoxShape CreateShape(FixVector3 position) => new BoxShape(position + new FixVector3(
            Fix64.FromRaw(CenterXRaw), Fix64.FromRaw(CenterYRaw), Fix64.FromRaw(CenterZRaw)),
            new FixVector3(Fix64.FromRaw(SizeXRaw), Fix64.FromRaw(SizeYRaw), Fix64.FromRaw(SizeZRaw)) * Fix64.Half,
            Rotation);

        internal void Write(BinaryWriter writer)
        {
            writer.Write(Enabled); writer.Write(Layer);
            writer.Write(CenterXRaw); writer.Write(CenterYRaw); writer.Write(CenterZRaw);
            writer.Write(SizeXRaw); writer.Write(SizeYRaw); writer.Write(SizeZRaw);
            writer.Write(RotationXRaw); writer.Write(RotationYRaw); writer.Write(RotationZRaw); writer.Write(RotationWRaw);
        }

        internal static BoxColliderConfig Read(BinaryReader reader)
        {
            var value = new BoxColliderConfig { Enabled = reader.ReadBoolean(), Layer = reader.ReadInt32(),
                CenterXRaw = reader.ReadInt64(), CenterYRaw = reader.ReadInt64(), CenterZRaw = reader.ReadInt64(),
                SizeXRaw = reader.ReadInt64(), SizeYRaw = reader.ReadInt64(), SizeZRaw = reader.ReadInt64(),
                RotationXRaw = reader.ReadInt64(), RotationYRaw = reader.ReadInt64(), RotationZRaw = reader.ReadInt64(), RotationWRaw = reader.ReadInt64() };
            value.Validate(); return value;
        }
    }
}
