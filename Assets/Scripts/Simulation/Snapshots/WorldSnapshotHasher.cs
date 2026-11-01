using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Hashing;

namespace Zelda.Simulation.Snapshots
{
    /// <summary>对帧末快照独立计算 XXH3_128bits，固定 seed=0。</summary>
    public static class WorldSnapshotHasher
    {
        public static SnapshotHash Compute(WorldSnapshot snapshot)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                WorldSnapshotSerializer.Write(writer, snapshot);
                writer.Flush();
                // 只散列实际写入的长度，缓冲区容量和旧数据不参与。
                var source = new ReadOnlySpan<byte>(stream.GetBuffer(), 0, (int)stream.Length);
                Span<byte> digest = stackalloc byte[SnapshotHash.ByteCount];
                XxHash128.Hash(source, digest, seed: 0);
                // 原库输出高位在前的大端字节；先转换为数值，协议仍按 Low64/High64 小端传输。
                return new SnapshotHash(BinaryPrimitives.ReadUInt64BigEndian(digest.Slice(8)),
                    BinaryPrimitives.ReadUInt64BigEndian(digest));
            }
        }
    }
}
