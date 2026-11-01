using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    internal static class PhysicsMath
    {
        // 算法容差是 0.01 mm，和定点数最小表示间隔分开。
        public static readonly Fix64 Tolerance = Fix64.FromRatio(1, 100000);
        public static readonly FixVector3 Up = new FixVector3(Fix64.Zero, Fix64.One, Fix64.Zero);
        public static Fix64 Min(Fix64 a, Fix64 b) => a < b ? a : b;
        public static Fix64 Max(Fix64 a, Fix64 b) => a > b ? a : b;
        public static Fix64 Abs(Fix64 a) => a < Fix64.Zero ? -a : a;
        public static Fix64 Clamp(Fix64 v, Fix64 min, Fix64 max) => Max(min, Min(max, v));
        public static Fix64 Axis(FixVector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;
        public static FixVector3 Axis(int i) => i == 0 ? new FixVector3(Fix64.One, Fix64.Zero, Fix64.Zero)
            : i == 1 ? Up : new FixVector3(Fix64.Zero, Fix64.Zero, Fix64.One);
        public static FixVector3 Horizontal(FixVector3 v) => new FixVector3(v.X, Fix64.Zero, v.Z);
    }
}
