using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    /// <summary>允许固定旋转的盒子；精确查询用 OBB，外接 AABB 只做粗筛。</summary>
    public readonly struct BoxShape
    {
        public readonly FixVector3 Center, HalfExtents;
        public readonly FixQuaternion Rotation;
        public BoxShape(FixVector3 center, FixVector3 halfExtents, FixQuaternion rotation)
        {
            if (halfExtents.X <= Fix64.Zero || halfExtents.Y <= Fix64.Zero || halfExtents.Z <= Fix64.Zero)
                throw new ArgumentException("盒子的半尺寸必须大于零。");
            Center = center; HalfExtents = halfExtents; Rotation = rotation.Normalized;
        }
        public FixVector3 ToLocal(FixVector3 world) => Rotation.Conjugate.Rotate(world - Center);
        public FixVector3 ToWorld(FixVector3 local) => Center + Rotation.Rotate(local);
        public Aabb Bounds
        {
            get
            {
                FixVector3 x = Rotation.Rotate(PhysicsMath.Axis(0)) * HalfExtents.X;
                FixVector3 y = Rotation.Rotate(PhysicsMath.Up) * HalfExtents.Y;
                FixVector3 z = Rotation.Rotate(PhysicsMath.Axis(2)) * HalfExtents.Z;
                var e = new FixVector3(PhysicsMath.Abs(x.X) + PhysicsMath.Abs(y.X) + PhysicsMath.Abs(z.X),
                    PhysicsMath.Abs(x.Y) + PhysicsMath.Abs(y.Y) + PhysicsMath.Abs(z.Y),
                    PhysicsMath.Abs(x.Z) + PhysicsMath.Abs(y.Z) + PhysicsMath.Abs(z.Z));
                return new Aabb(Center - e, Center + e);
            }
        }
    }
}
