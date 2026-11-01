using System;
using System.IO;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Configs
{
    [Serializable]
    public sealed class CharacterControllerConfig
    {
        public uint CollisionMask = uint.MaxValue;
        public long SkinWidthRaw = Fix64.FromDecimal(0.02m).RawValue;
        public long StepOffsetRaw = Fix64.FromDecimal(0.25m).RawValue;
        // 配置保存余弦，模拟不计算三角函数；面板显示角度。
        public long SlopeLimitCosRaw = Fix64.FromDecimal(0.7071067812m).RawValue;
        public long GroundProbeDistanceRaw = Fix64.FromDecimal(0.08m).RawValue;
        public CharacterControllerConfig Clone() => (CharacterControllerConfig)MemberwiseClone();

        public Fix64 SkinWidth => Fix64.FromRaw(SkinWidthRaw);
        public Fix64 StepOffset => Fix64.FromRaw(StepOffsetRaw);
        public Fix64 SlopeLimitCos => Fix64.FromRaw(SlopeLimitCosRaw);
        public Fix64 GroundProbeDistance => Fix64.FromRaw(GroundProbeDistanceRaw);

        public void Validate()
        {
            if (SkinWidthRaw < Physics.PhysicsMath.Tolerance.RawValue * 4 || StepOffsetRaw < 0
                || GroundProbeDistanceRaw < 0 || SlopeLimitCosRaw <= 0 || SlopeLimitCosRaw > Fix64.Scale)
                throw new ArgumentException("接触余量至少为 0.00004 米，台阶与探地距离不能为负，坡度应在 0 到 90 度（不含 90）之间。");
        }
        internal void Write(BinaryWriter writer)
        {
            writer.Write(CollisionMask); writer.Write(SkinWidthRaw); writer.Write(StepOffsetRaw);
            writer.Write(SlopeLimitCosRaw); writer.Write(GroundProbeDistanceRaw);
        }
        internal static CharacterControllerConfig Read(BinaryReader reader)
        {
            var value = new CharacterControllerConfig { CollisionMask = reader.ReadUInt32(), SkinWidthRaw = reader.ReadInt64(),
                StepOffsetRaw = reader.ReadInt64(), SlopeLimitCosRaw = reader.ReadInt64(), GroundProbeDistanceRaw = reader.ReadInt64() };
            value.Validate(); return value;
        }
    }
}
