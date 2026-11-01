using System;

namespace Zelda.Simulation.Math
{
    /// <summary>定点旋转；配置边界归一化，模拟中只做定点坐标变换。</summary>
    public readonly struct FixQuaternion
    {
        public readonly Fix64 X, Y, Z, W;
        public static readonly FixQuaternion Identity = new FixQuaternion(Fix64.Zero, Fix64.Zero, Fix64.Zero, Fix64.One);

        public FixQuaternion(Fix64 x, Fix64 y, Fix64 z, Fix64 w)
        { X = x; Y = y; Z = z; W = w; }

        public FixQuaternion Normalized
        {
            get
            {
                Fix64 length = Fix64.Sqrt(X * X + Y * Y + Z * Z + W * W);
                if (length == Fix64.Zero) throw new ArgumentException("旋转四元数不能为零。");
                return new FixQuaternion(X / length, Y / length, Z / length, W / length);
            }
        }

        public FixQuaternion Conjugate => new FixQuaternion(-X, -Y, -Z, W);

        /// <summary>将本地 +Z 对齐给定三维方向，尽量保持世界 +Y 朝上；全程使用定点运算。</summary>
        public static FixQuaternion LookRotation(FixVector3 forward)
        {
            forward = forward.Normalized;
            if (forward.X == Fix64.Zero && forward.Y == Fix64.Zero && forward.Z == Fix64.Zero)
                throw new ArgumentException("面朝方向不能为零。", nameof(forward));
            FixVector3 right = FixVector3.Cross(new FixVector3(Fix64.Zero, Fix64.One, Fix64.Zero), forward).Normalized;
            // 正上/正下与世界上方向平行，固定使用 +X，保证结果确定。
            if (right.X == Fix64.Zero && right.Z == Fix64.Zero)
                right = new FixVector3(Fix64.One, Fix64.Zero, Fix64.Zero);
            FixVector3 up = FixVector3.Cross(forward, right);
            Fix64 trace = right.X + up.Y + forward.Z;
            Fix64 two = Fix64.FromInt(2);
            FixQuaternion rotation;
            if (trace > Fix64.Zero)
            {
                Fix64 s = Fix64.Sqrt(Fix64.One + trace) * two;
                rotation = new FixQuaternion((up.Z - forward.Y) / s, (forward.X - right.Z) / s,
                    (right.Y - up.X) / s, s / Fix64.FromInt(4));
            }
            else if (right.X > up.Y && right.X > forward.Z)
            {
                Fix64 s = Fix64.Sqrt(Fix64.One + right.X - up.Y - forward.Z) * two;
                rotation = new FixQuaternion(s / Fix64.FromInt(4), (up.X + right.Y) / s,
                    (forward.X + right.Z) / s, (up.Z - forward.Y) / s);
            }
            else if (up.Y > forward.Z)
            {
                Fix64 s = Fix64.Sqrt(Fix64.One + up.Y - right.X - forward.Z) * two;
                rotation = new FixQuaternion((up.X + right.Y) / s, s / Fix64.FromInt(4),
                    (forward.Y + up.Z) / s, (forward.X - right.Z) / s);
            }
            else
            {
                Fix64 s = Fix64.Sqrt(Fix64.One + forward.Z - right.X - up.Y) * two;
                rotation = new FixQuaternion((forward.X + right.Z) / s, (forward.Y + up.Z) / s,
                    s / Fix64.FromInt(4), (right.Y - up.X) / s);
            }
            return rotation.Normalized;
        }

        public FixVector3 Rotate(FixVector3 value)
        {
            var xyz = new FixVector3(X, Y, Z);
            FixVector3 t = FixVector3.Cross(xyz, value) * Fix64.FromInt(2);
            return value + t * W + FixVector3.Cross(xyz, t);
        }
    }
}
