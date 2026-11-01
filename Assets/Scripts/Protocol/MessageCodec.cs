using System;
using System.IO;
using System.Text;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Math;
using Zelda.Simulation.World;
using Zelda.Simulation.Snapshots;

namespace Zelda.Protocol
{
    /// <summary>KCP 一条可靠消息对应一条协议。BinaryWriter/Reader 的整数是小端；定点数传 RawValue。</summary>
    public static class MessageCodec
    {
        // 版本 14：输入和组件快照包含跳跃按下序号。
        public const int Version = 14;
        public const int MaxPlayers = 16;
        public const int MaxActors = 65536;

        private static byte[] Write(MessageType type, Action<BinaryWriter> body)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write((byte)type);
                body(writer);
                return stream.ToArray();
            }
        }

        private static bool Read<T>(ArraySegment<byte> data, MessageType type, Func<BinaryReader, T> body, out T message)
        {
            message = default!;
            if (data.Array == null || data.Count == 0 || data.Array[data.Offset] != (byte)type) return false;
            try
            {
                using (var stream = new MemoryStream(data.Array, data.Offset, data.Count, false))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    reader.ReadByte();
                    T result = body(reader);
                    if (stream.Position != stream.Length) return false;
                    message = result;
                    return true;
                }
            }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
            catch (ArgumentException) { return false; }
            catch (FormatException) { return false; }
        }

        public static byte[] Encode(JoinRequest value) => Write(MessageType.JoinRequest, w =>
        { w.Write(value.Version); w.Write(value.ConfigHash); });
        public static byte[] Encode(JoinResponse value) => Write(MessageType.JoinResponse, w => w.Write(value.PlayerId));
        public static byte[] Encode(JoinRejected value) => Write(MessageType.JoinRejected, w => w.Write(value.Reason));
        public static byte[] Encode(SnapshotRequest value) => Write(MessageType.SnapshotRequest, w => { });
        public static byte[] Encode(MoveInput value) => Write(MessageType.MoveInput, w =>
        { w.Write(value.Sequence); w.Write(value.TargetFrame); w.Write(value.MoveX.RawValue); w.Write(value.MoveZ.RawValue); w.Write(value.RunPressed); w.Write(value.JumpSequence); });
        public static byte[] Encode(InputArrivalFeedback value) => Write(MessageType.InputArrivalFeedback, w =>
        {
            if (value.Sequence <= 0 || value.TargetFrame <= 0 || value.ServerFrame < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            w.Write(value.Sequence); w.Write(value.TargetFrame); w.Write(value.ServerFrame);
        });

        public static bool TryDecode(ArraySegment<byte> data, out JoinRequest value) => Read(data, MessageType.JoinRequest,
            r => { int version = r.ReadInt32(); string hash = r.ReadString();
                if (hash.Length != 64) throw new InvalidDataException(); return new JoinRequest(hash, version); }, out value);
        public static bool TryDecode(ArraySegment<byte> data, out JoinResponse value) => Read(data, MessageType.JoinResponse,
            r => new JoinResponse(ReadId(r)), out value);
        public static bool TryDecode(ArraySegment<byte> data, out JoinRejected value) => Read(data, MessageType.JoinRejected,
            r => new JoinRejected(r.ReadString()), out value);
        public static bool TryDecode(ArraySegment<byte> data, out SnapshotRequest value) => Read(data, MessageType.SnapshotRequest,
            r => new SnapshotRequest(), out value);
        public static bool TryDecode(ArraySegment<byte> data, out MoveInput value) => Read(data, MessageType.MoveInput,
            r => new MoveInput(ReadId(r), ReadId(r), ReadAxis(r), ReadAxis(r), r.ReadBoolean(), ReadJumpSequence(r)), out value);
        public static bool TryDecode(ArraySegment<byte> data, out InputArrivalFeedback value) => Read(data, MessageType.InputArrivalFeedback,
            r => {
                long sequence = ReadId(r), targetFrame = ReadId(r), serverFrame = r.ReadInt64();
                if (serverFrame < 0) throw new InvalidDataException();
                return new InputArrivalFeedback(sequence, targetFrame, serverFrame);
            }, out value);

        public static byte[] Encode(FrameCommands frame) => Write(MessageType.FrameCommands, w =>
        {
            w.Write(frame.Frame);
            w.Write(frame.RemovedActors.Length);
            foreach (long id in frame.RemovedActors) w.Write(id);
            WorldSnapshotSerializer.WriteActors(w, frame.SpawnedActors);
            WorldSnapshotSerializer.WritePlayers(w, frame.JoinedPlayers);
            w.Write(frame.Moves.Length);
            foreach (PlayerMove input in frame.Moves)
            { w.Write(input.PlayerId); w.Write(input.MoveX.RawValue); w.Write(input.MoveZ.RawValue); w.Write(input.RunPressed); w.Write(input.JumpSequence); }
            WriteHash(w, frame.StateHash);
        });

        public static bool TryDecode(ArraySegment<byte> data, out FrameCommands value) => Read(data, MessageType.FrameCommands, r =>
        {
            var frame = new FrameCommands { Frame = ReadId(r), RemovedActors = new long[ReadCount(r, MaxActors)] };
            long previous = 0;
            for (int i = 0; i < frame.RemovedActors.Length; i++)
            {
                long id = ReadId(r);
                if (id <= previous) throw new InvalidDataException();
                frame.RemovedActors[i] = previous = id;
            }
            frame.SpawnedActors = ReadActors(r);
            frame.JoinedPlayers = ReadPlayers(r);
            frame.Moves = new PlayerMove[ReadCount(r, MaxPlayers)];
            previous = 0;
            for (int i = 0; i < frame.Moves.Length; i++)
            {
                long id = ReadId(r);
                if (id <= previous) throw new InvalidDataException();
                frame.Moves[i] = new PlayerMove(id, ReadAxis(r), ReadAxis(r), r.ReadBoolean(), ReadJumpSequence(r));
                previous = id;
            }
            frame.StateHash = ReadHash(r);
            return frame;
        }, out value);

        public static byte[] Encode(WorldSnapshot snapshot) => Write(MessageType.WorldSnapshot, w =>
        { WorldSnapshotSerializer.Write(w, snapshot); WriteHash(w, snapshot.StateHash); });

        public static bool TryDecode(ArraySegment<byte> data, out WorldSnapshot value) => Read(data, MessageType.WorldSnapshot, r =>
        {
            var snapshot = new WorldSnapshot
            {
                Frame = r.ReadInt64(), TickRate = r.ReadInt32(), LastProcId = r.ReadInt64(),
                Actors = ReadActors(r), Players = ReadPlayers(r)
            };
            if (snapshot.Frame < 0 || snapshot.TickRate != RootProc.Ins.TickRate || snapshot.LastProcId < 0) throw new InvalidDataException();
            var actorIds = new System.Collections.Generic.HashSet<long>();
            foreach (ActorSnapshot actor in snapshot.Actors)
            {
                if (actor.ActorId > snapshot.LastProcId) throw new InvalidDataException();
                actorIds.Add(actor.ActorId);
            }
            foreach (PlayerBinding player in snapshot.Players)
                if (!actorIds.Contains(player.ActorId)) throw new InvalidDataException();
            snapshot.StateHash = ReadHash(r);
            return snapshot;
        }, out value);

        private static void WriteHash(BinaryWriter writer, SnapshotHash hash)
        {
            writer.Write(hash.Low64);
            writer.Write(hash.High64);
        }

        private static SnapshotHash ReadHash(BinaryReader reader) => new SnapshotHash(reader.ReadUInt64(), reader.ReadUInt64());

        private static ActorSnapshot[] ReadActors(BinaryReader reader)
        {
            var actors = new ActorSnapshot[ReadCount(reader, MaxActors)];
            long previous = 0;
            for (int i = 0; i < actors.Length; i++)
            {
                long id = ReadId(reader);
                if (id <= previous) throw new InvalidDataException();
                previous = id;
                var actor = new ActorSnapshot(id, ReadName(reader));
                actor.Components = new CompSnapshot[ReadCount(reader, 128)];
                string previousType = "";
                for (int j = 0; j < actor.Components.Length; j++)
                {
                    string type = ReadName(reader);
                    if (string.CompareOrdinal(type, previousType) <= 0) throw new InvalidDataException();
                    previousType = type;
                    int length = ReadCount(reader, 65536);
                    byte[] state = reader.ReadBytes(length);
                    if (state.Length != length) throw new EndOfStreamException();
                    actor.Components[j] = new CompSnapshot(type, state);
                }
                actors[i] = actor;
            }
            return actors;
        }

        private static PlayerBinding[] ReadPlayers(BinaryReader reader)
        {
            var players = new PlayerBinding[ReadCount(reader, MaxPlayers)];
            long previous = 0;
            var actorIds = new System.Collections.Generic.HashSet<long>();
            for (int i = 0; i < players.Length; i++)
            {
                long playerId = ReadId(reader), actorId = ReadId(reader);
                if (playerId <= previous || !actorIds.Add(actorId)) throw new InvalidDataException();
                previous = playerId;
                players[i] = new PlayerBinding(playerId, actorId);
            }
            return players;
        }

        private static string ReadName(BinaryReader reader)
        {
            string name = reader.ReadString();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 512) throw new InvalidDataException();
            return name;
        }

        private static int ReadCount(BinaryReader reader, int max)
        { int count = reader.ReadInt32(); if (count < 0 || count > max) throw new InvalidDataException(); return count; }
        private static long ReadId(BinaryReader reader)
        { long id = reader.ReadInt64(); if (id <= 0) throw new InvalidDataException(); return id; }
        private static long ReadJumpSequence(BinaryReader reader)
        { long value = reader.ReadInt64(); if (value < 0) throw new InvalidDataException(); return value; }
        private static Fix64 ReadAxis(BinaryReader reader)
        {
            Fix64 value = Fix64.FromRaw(reader.ReadInt64());
            if (value < -Fix64.One || value > Fix64.One) throw new InvalidDataException();
            return value;
        }
    }
}
