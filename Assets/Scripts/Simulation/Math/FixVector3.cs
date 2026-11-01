namespace Zelda.Simulation.Math
{
    /// <summary>
    /// 由三个 Fix64 分量组成的三维向量，可表示位置、方向或速度。
    /// 各分量的舍入和溢出规则与 Fix64 相同，不依赖 Unity 类型。
    /// </summary>
    public readonly struct FixVector3
    {
        public Fix64 X { get; }
        public Fix64 Y { get; }
        public Fix64 Z { get; }

        public static readonly FixVector3 Zero = new FixVector3(Fix64.Zero, Fix64.Zero, Fix64.Zero);

        /// <summary>长度平方；中间计算遵守 Fix64 的截断和溢出规则。</summary>
        public Fix64 LengthSquared => X * X + Y * Y + Z * Z;
        public Fix64 Length => Fix64.Sqrt(LengthSquared);

        /// <summary>返回同方向的单位向量，不修改原向量；零向量仍返回零。</summary>
        public FixVector3 Normalized
        {
            get
            {
                // 先按绝对值最大的分量缩放，避免平方溢出或极小方向被截成零。
                Fix64 scale = X;
                if (Fix64.Magnitude(Y.RawValue) > Fix64.Magnitude(scale.RawValue)) scale = Y;
                if (Fix64.Magnitude(Z.RawValue) > Fix64.Magnitude(scale.RawValue)) scale = Z;
                if (scale == Fix64.Zero) return Zero;

                FixVector3 scaled = this / scale;
                Fix64 length = scaled.Length;
                // scale 可能为负，需要恢复原方向；保留符号也能处理 long.MinValue。
                return scaled / (scale < Fix64.Zero ? -length : length);
            }
        }

        public FixVector3(Fix64 x, Fix64 y, Fix64 z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>点积；结果小于零表示两个向量的夹角超过 90 度。</summary>
        public static Fix64 Dot(FixVector3 a, FixVector3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static FixVector3 Cross(FixVector3 a, FixVector3 b) => new FixVector3(
            a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        /// <summary>向目标靠近，最多移动 maxDelta（非负），到达后不越过目标。</summary>
        public static FixVector3 MoveTowards(FixVector3 current, FixVector3 target, Fix64 maxDelta)
        {
            FixVector3 difference = target - current;
            Fix64 distance = difference.Length;
            if (distance <= maxDelta) return target;
            return current + difference / distance * maxDelta;
        }

        // 向量加减：分别计算对应的 X、Y、Z 分量。
        public static FixVector3 operator +(FixVector3 a, FixVector3 b)
        {
            return new FixVector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static FixVector3 operator -(FixVector3 a, FixVector3 b)
        {
            return new FixVector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        // 取反：三个分量同时改变符号。
        public static FixVector3 operator -(FixVector3 value)
        {
            return new FixVector3(-value.X, -value.Y, -value.Z);
        }

        // 乘一个定点数：对三个分量使用相同的缩放倍数。
        public static FixVector3 operator *(FixVector3 vector, Fix64 scalar)
        {
            return new FixVector3(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);
        }

        public static FixVector3 operator *(Fix64 scalar, FixVector3 vector)
        {
            return vector * scalar;
        }

        public static FixVector3 operator /(FixVector3 vector, Fix64 scalar)
        {
            return new FixVector3(vector.X / scalar, vector.Y / scalar, vector.Z / scalar);
        }
    }
}
