using System;
using System.IO;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Configs
{
    [Serializable]
    public sealed class CapsuleColliderConfig
    {
        public long CenterXRaw, CenterYRaw = Fix64.Scale, CenterZRaw;
        public long RadiusRaw = Fix64.FromDecimal(0.3m).RawValue;
        public long HeightRaw = Fix64.FromInt(2).RawValue;
        public CapsuleColliderConfig Clone() => (CapsuleColliderConfig)MemberwiseClone();

        public void Validate()
        {
            if (RadiusRaw <= 0 || HeightRaw <= 0 || RadiusRaw > HeightRaw / 2)
                throw new ArgumentException("胶囊半径必须大于零，总高度必须至少是直径。");
        }

        public CapsuleShape CreateShape(FixVector3 position) => new CapsuleShape(position + new FixVector3(
            Fix64.FromRaw(CenterXRaw), Fix64.FromRaw(CenterYRaw), Fix64.FromRaw(CenterZRaw)),
            Fix64.FromRaw(RadiusRaw), Fix64.FromRaw(HeightRaw));

        internal void Write(BinaryWriter writer)
        {
            writer.Write(CenterXRaw); writer.Write(CenterYRaw); writer.Write(CenterZRaw);
            writer.Write(RadiusRaw); writer.Write(HeightRaw);
        }
        internal static CapsuleColliderConfig Read(BinaryReader reader)
        {
            var value = new CapsuleColliderConfig { CenterXRaw = reader.ReadInt64(), CenterYRaw = reader.ReadInt64(),
                CenterZRaw = reader.ReadInt64(), RadiusRaw = reader.ReadInt64(), HeightRaw = reader.ReadInt64() };
            value.Validate(); return value;
        }
    }
}
