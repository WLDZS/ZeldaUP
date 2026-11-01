#nullable enable
using System;
using System.Globalization;

namespace Zelda.Networking.Snapshots
{
    /// <summary>XXH3 的 128 位结果；协议按 Low64、High64 各写一个小端 UInt64。</summary>
    public readonly struct SnapshotHash : IEquatable<SnapshotHash>
    {
        public const int ByteCount = 16;
        public readonly ulong Low64;
        public readonly ulong High64;

        public SnapshotHash(ulong low64, ulong high64)
        {
            Low64 = low64;
            High64 = high64;
        }

        public bool Equals(SnapshotHash other) => Low64 == other.Low64 && High64 == other.High64;
        public override bool Equals(object? obj) => obj is SnapshotHash other && Equals(other);
        public override int GetHashCode() => unchecked((int)(Low64 ^ (Low64 >> 32) ^ High64 ^ (High64 >> 32)));
        public static bool operator ==(SnapshotHash left, SnapshotHash right) => left.Equals(right);
        public static bool operator !=(SnapshotHash left, SnapshotHash right) => !left.Equals(right);

        // 日志显示高位在前的完整 32 位十六进制数，避免丢失任意一半结果。
        public override string ToString() => High64.ToString("X16", CultureInfo.InvariantCulture)
            + Low64.ToString("X16", CultureInfo.InvariantCulture);
    }
}
