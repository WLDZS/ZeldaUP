using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    /// <summary>沿世界 Y 轴的胶囊；Height 包含两端半球，Center 是世界中心。</summary>
    public readonly struct CapsuleShape
    {
        public readonly FixVector3 Center;
        public readonly Fix64 Radius, Height;
        public CapsuleShape(FixVector3 center, Fix64 radius, Fix64 height)
        {
            if (radius <= Fix64.Zero || height <= Fix64.Zero || radius > height * Fix64.Half)
                throw new ArgumentException("胶囊半径必须大于零，总高度不能小于直径。");
            Center = center; Radius = radius; Height = height;
        }
        public Fix64 HalfSegment => Height * Fix64.Half - Radius;
        public FixVector3 Bottom => Center - PhysicsMath.Up * HalfSegment;
        public FixVector3 Top => Center + PhysicsMath.Up * HalfSegment;
        public CapsuleShape Translated(FixVector3 delta) => new CapsuleShape(Center + delta, Radius, Height);
        public CapsuleShape Inflated(Fix64 margin) => new CapsuleShape(Center, Radius + margin, Height + margin * Fix64.FromInt(2));
        public Aabb Bounds
        {
            get
            {
                var extents = new FixVector3(Radius, Height * Fix64.Half, Radius);
                return new Aabb(Center - extents, Center + extents);
            }
        }
    }
}
