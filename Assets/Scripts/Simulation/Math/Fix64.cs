#nullable enable

using System;
using System.Globalization;

namespace Zelda.Simulation.Math
{
    /// <summary>
    /// 有符号 Q32.32 定点数：实际值 = RawValue / 2^32。
    /// 范围 [-2147483648, 2147483648 - 2^-32]，精度为 2^-32。
    /// 丢弃的小数统一向零截断；结果溢出抛出 OverflowException，除零抛出 DivideByZeroException。
    /// 核心算术只使用整数，不依赖 Unity、浮点数、Int128 或 BigInteger。
    /// </summary>
    public readonly struct Fix64 : IEquatable<Fix64>, IComparable<Fix64>
    {
        public const int FractionalBits = 32;
        public const long Scale = 1L << FractionalBits;
        private const ulong NegativeLimit = 1UL << 63;

        /// <summary>已经放大 Scale 倍的原始值；网络和存档可保存此值。</summary>
        public long RawValue { get; }

        public static readonly Fix64 Zero = FromRaw(0);
        public static readonly Fix64 One = FromRaw(Scale);
        public static readonly Fix64 Half = FromRaw(Scale / 2);
        /// <summary>最小表示间隔，不应直接当作所有碰撞算法的容差。</summary>
        public static readonly Fix64 Epsilon = FromRaw(1);
        public static readonly Fix64 MinValue = FromRaw(long.MinValue);
        public static readonly Fix64 MaxValue = FromRaw(long.MaxValue);

        private Fix64(long rawValue) { RawValue = rawValue; }

        public static Fix64 FromRaw(long rawValue) => new Fix64(rawValue);
        public static Fix64 FromInt(int value) => FromRaw((long)value * Scale);

        /// <summary>从整数比例构造，例如 FromRatio(1, 60)；避免先经过 float/double。</summary>
        public static Fix64 FromRatio(long numerator, long denominator)
        {
            return FromSignedMagnitude(
                DivideMagnitude(Magnitude(numerator), Magnitude(denominator)),
                (numerator < 0) != (denominator < 0));
        }

        /// <summary>配置/常量入口，例如 FromDecimal(1.5m)；模拟热路径使用整数构造及定点算术。</summary>
        public static Fix64 FromDecimal(decimal value)
        {
            return FromRaw(checked((long)decimal.Truncate(value * Scale)));
        }

        /// <summary>本地输入边界入口：将已有 float 转成定点数，向零截断；确定性模拟中不调用。</summary>
        public static Fix64 FromFloat(float value)
        {
            return FromRaw(checked((long)((double)value * Scale)));
        }

        /// <summary>非负数的平方根，结果向下截断到最近的定点数；只使用整数运算。</summary>
        public static Fix64 Sqrt(Fix64 value)
        {
            if (value.RawValue < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "负数不能计算实数平方根。");

            ulong raw = (ulong)value.RawValue;
            ulong root = 0;
            ulong remainder = 0;
            // 结果原始值 = sqrt(raw * Scale)。逐次读取两位，末尾补 32 个零，
            // 避免真的把 raw 左移 32 位后溢出；每轮确定平方根的一位。
            for (int bit = 62; bit >= -FractionalBits; bit -= 2)
            {
                ulong pair = bit >= 0 ? (raw >> bit) & 3UL : 0;
                remainder = (remainder << 2) | pair;
                root <<= 1;
                ulong trial = (root << 1) | 1UL;
                if (remainder >= trial)
                {
                    remainder -= trial;
                    root++;
                }
            }
            return FromRaw((long)root);
        }

        public int ToInt() => (int)(RawValue / Scale);
        /// <summary>仅用于 Unity 表现输出，不应将浮点结果写回模拟。</summary>
        public float ToFloat() => (float)RawValue / Scale;
        public double ToDouble() => (double)RawValue / Scale;
        public decimal ToDecimal() => (decimal)RawValue / Scale;
        /// <summary>用于日志显示；精确存档/传输应使用 RawValue，不依赖文本往返。</summary>
        public override string ToString() => ToDecimal().ToString(CultureInfo.InvariantCulture);

        public static Fix64 operator +(Fix64 a, Fix64 b) => FromRaw(checked(a.RawValue + b.RawValue));
        public static Fix64 operator -(Fix64 a, Fix64 b) => FromRaw(checked(a.RawValue - b.RawValue));
        public static Fix64 operator -(Fix64 value) => FromRaw(checked(-value.RawValue));
        public static Fix64 operator +(Fix64 value) => value;

        public static Fix64 operator *(Fix64 a, Fix64 b)
        {
            ulong x = Magnitude(a.RawValue);
            ulong y = Magnitude(b.RawValue);

            // 拆成 32 位两段，计算 (x * y) / 2^32，避免先做 long 乘法导致中间溢出。
            ulong xHigh = x >> FractionalBits;
            ulong xLow = x & uint.MaxValue;
            ulong yHigh = y >> FractionalBits;
            ulong yLow = y & uint.MaxValue;
            ulong high = xHigh * yHigh;
            if (high > uint.MaxValue)
                throw new OverflowException("Fix64 multiplication overflow.");

            ulong magnitude = checked((high << FractionalBits)
                + xHigh * yLow + xLow * yHigh
                + ((xLow * yLow) >> FractionalBits));
            return FromSignedMagnitude(magnitude, (a.RawValue < 0) != (b.RawValue < 0));
        }

        public static Fix64 operator /(Fix64 a, Fix64 b) => FromRatio(a.RawValue, b.RawValue);

        public static bool operator ==(Fix64 a, Fix64 b) => a.RawValue == b.RawValue;
        public static bool operator !=(Fix64 a, Fix64 b) => a.RawValue != b.RawValue;
        public static bool operator <(Fix64 a, Fix64 b) => a.RawValue < b.RawValue;
        public static bool operator >(Fix64 a, Fix64 b) => a.RawValue > b.RawValue;
        public static bool operator <=(Fix64 a, Fix64 b) => a.RawValue <= b.RawValue;
        public static bool operator >=(Fix64 a, Fix64 b) => a.RawValue >= b.RawValue;
        public bool Equals(Fix64 other) => RawValue == other.RawValue;
        public override bool Equals(object? obj) => obj is Fix64 other && Equals(other);
        public int CompareTo(Fix64 other) => RawValue.CompareTo(other.RawValue);
        public override int GetHashCode() => unchecked((int)RawValue ^ (int)(RawValue >> 32));

        // 不能直接 Math.Abs(long.MinValue)，它的正数绝对值只能放在 ulong 中。
        internal static ulong Magnitude(long value)
        {
            return value < 0 ? (ulong)(-(value + 1)) + 1UL : (ulong)value;
        }

        private static Fix64 FromSignedMagnitude(ulong magnitude, bool negative)
        {
            ulong limit = negative ? NegativeLimit : (ulong)long.MaxValue;
            if (magnitude > limit)
                throw new OverflowException("Fix64 result is outside its representable range.");
            if (negative && magnitude == NegativeLimit)
                return MinValue;
            return FromRaw(negative ? -(long)magnitude : (long)magnitude);
        }

        private static ulong DivideMagnitude(ulong numerator, ulong denominator)
        {
            if (denominator == 0)
                throw new DivideByZeroException();

            ulong integer = numerator / denominator;
            if (integer > (NegativeLimit >> FractionalBits))
                throw new OverflowException("Fix64 division overflow.");

            ulong remainder = numerator % denominator;
            ulong fraction = 0;
            // 二进制长除法生成 32 位小数，避免 numerator * Scale 中间溢出。
            // remainder < denominator <= 2^63，因此左移一次仍可安全放进 ulong。
            for (int bit = 0; bit < FractionalBits; bit++)
            {
                remainder <<= 1;
                fraction <<= 1;
                if (remainder >= denominator)
                {
                    remainder -= denominator;
                    fraction |= 1;
                }
            }
            return (integer << FractionalBits) | fraction;
        }
    }
}
