using Zelda.Simulation.World;
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;

namespace Zelda.Simulation.Prediction
{
    /// <summary>单世界客户端预测：保存帧末状态，按连续权威命令确认，猜错时恢复并重放。</summary>
    public sealed class ClientPrediction
    {
        public const int MaxPredictionFrames = 9999;
        // 额外保留确认帧，供首个未确认帧回滚时恢复基准。
        private const int HistoryCapacity = MaxPredictionFrames + 1;

        private sealed class HistoryFrame
        {
            public WorldSnapshot Snapshot = null!;
            public FrameCommands Commands = null!;
            public PlayerMove LocalInput;
        }

        private readonly SimulationWorld world;
        private readonly long localPlayerId;
        private readonly HistoryFrame?[] history = new HistoryFrame?[HistoryCapacity];
        private readonly SortedDictionary<long, FrameCommands> authoritative = new SortedDictionary<long, FrameCommands>();

        public long ConfirmedFrame { get; private set; }
        public long PredictedFrame => world.Frame;
        public bool NeedsSnapshot { get; private set; }
        public long RollbackCount { get; private set; }
        public int LastRollbackDepth { get; private set; }
        public long SimulatedFrameCount { get; private set; }
        public SnapshotHash LastConfirmedHash { get; private set; }
        public SnapshotHash LastServerHash { get; private set; }

        /// <summary>第一参数是权威同帧的本地状态，StateHash 已计算；第二参数是服务器哈希。</summary>
        public event Action<WorldSnapshot, SnapshotHash>? StateChecked;

        public ClientPrediction(SimulationWorld world, long localPlayerId)
        {
            this.world = world;
            this.localPlayerId = localPlayerId;
            ConfirmedFrame = world.Frame;
            LastConfirmedHash = SaveFrame(new FrameCommands { Frame = world.Frame }, default).Snapshot.StateHash;
        }

        /// <summary>只在产生新的逻辑帧时调用；重放不会重新采集或上报设备输入。</summary>
        public bool Predict(PlayerMove localInput)
        {
            if (NeedsSnapshot || PredictedFrame - ConfirmedFrame >= MaxPredictionFrames) return false;
            Step(PredictCommands(PredictedFrame + 1, localInput), localInput);
            return true;
        }

        public void Receive(FrameCommands commands)
        {
            if (commands.Frame <= ConfirmedFrame || NeedsSnapshot) return;
            authoritative[commands.Frame] = commands;
            ConfirmAvailableFrames();
        }

        /// <summary>先登记整批权威命令，再统一确认，避免同一批消息反复重演相同历史。</summary>
        public void Receive(IReadOnlyList<FrameCommands> commands)
        {
            if (NeedsSnapshot) return;
            for (int i = 0; i < commands.Count; i++)
            {
                FrameCommands frame = commands[i];
                if (frame.Frame > ConfirmedFrame) authoritative[frame.Frame] = frame;
            }
            ConfirmAvailableFrames();
        }

        /// <summary>以快照帧末为新基准；仅重放它之后仍在历史中的本地输入，不重新发送。</summary>
        public void RestoreSnapshot(WorldSnapshot snapshot)
        {
            if (snapshot.Frame < ConfirmedFrame) return;
            var pending = new List<PlayerMove>();
            for (long frame = snapshot.Frame + 1; frame <= PredictedFrame; frame++)
            {
                HistoryFrame? saved = GetHistory(frame);
                if (saved == null)
                {
                    pending.Clear();
                    break;
                }
                pending.Add(saved.LocalInput);
            }

            bool wasReplaying = world.IsReplaying;
            world.IsReplaying = true;
            try
            {
                world.RestoreSnapshot(snapshot);
                Array.Clear(history, 0, history.Length);
                foreach (long frame in authoritative.Keys.Where(frame => frame <= snapshot.Frame).ToArray())
                    authoritative.Remove(frame);
                NeedsSnapshot = false;
                HistoryFrame baseline = SaveFrame(new FrameCommands { Frame = snapshot.Frame }, default);
                if (!CheckState(baseline.Snapshot, snapshot.StateHash)) return;

                ConfirmedFrame = snapshot.Frame;
                foreach (PlayerMove localInput in pending)
                {
                    long frame = PredictedFrame + 1;
                    FrameCommands commands = authoritative.TryGetValue(frame, out FrameCommands? received)
                        ? received : PredictCommands(frame, localInput);
                    Step(commands, localInput);
                }
                ConfirmAvailableFrames();
            }
            finally { world.IsReplaying = wasReplaying; }
        }

        private void ConfirmAvailableFrames()
        {
            while (!NeedsSnapshot && authoritative.TryGetValue(ConfirmedFrame + 1, out FrameCommands? commands))
            {
                HistoryFrame? saved;
                if (commands.Frame > PredictedFrame)
                    saved = Step(commands, LocalInput(commands));
                else
                {
                    saved = GetHistory(commands.Frame);
                    if (saved == null)
                    {
                        NeedsSnapshot = true;
                        return;
                    }
                    if (!SameCommands(saved.Commands, commands))
                    {
                        if (!ReplayFrom(commands.Frame)) return;
                        saved = GetHistory(commands.Frame)!;
                    }
                }

                if (!CheckState(saved.Snapshot, commands.StateHash)) return;
                ConfirmedFrame = commands.Frame;
                authoritative.Remove(commands.Frame);
            }
        }

        private bool ReplayFrom(long frame)
        {
            long previousPrediction = PredictedFrame;
            HistoryFrame? baseline = GetHistory(frame - 1);
            if (baseline == null)
            {
                NeedsSnapshot = true;
                return false;
            }
            var inputs = new List<PlayerMove>();
            for (long current = frame; current <= previousPrediction; current++)
            {
                HistoryFrame? saved = GetHistory(current);
                if (saved == null)
                {
                    NeedsSnapshot = true;
                    return false;
                }
                inputs.Add(saved.LocalInput);
            }

            bool wasReplaying = world.IsReplaying;
            world.IsReplaying = true;
            try
            {
                world.RestoreSnapshot(baseline.Snapshot);
                foreach (PlayerMove localInput in inputs)
                {
                    long current = PredictedFrame + 1;
                    FrameCommands commands = authoritative.TryGetValue(current, out FrameCommands? received)
                        ? received : PredictCommands(current, localInput);
                    Step(commands, localInput);
                }
                RollbackCount++;
                LastRollbackDepth = inputs.Count;
                return true;
            }
            finally { world.IsReplaying = wasReplaying; }
        }

        private FrameCommands PredictCommands(long frame, PlayerMove localInput)
        {
            var moves = new PlayerMove[world.Players.Count];
            int index = 0;
            foreach (var player in world.Players)
            {
                InputStateComp input = world.GetActor(player.Value).Components.Get<InputStateComp>()!;
                moves[index++] = player.Key == localPlayerId ? localInput
                    : new PlayerMove(player.Key, input.MoveX, input.MoveZ, input.RunPressed, input.JumpSequence);
            }
            return new FrameCommands { Frame = frame, Moves = moves };
        }

        private PlayerMove LocalInput(FrameCommands commands)
        {
            foreach (PlayerMove input in commands.Moves)
                if (input.PlayerId == localPlayerId) return input;
            return default;
        }

        private HistoryFrame Step(FrameCommands commands, PlayerMove localInput)
        {
            world.Step(commands);
            SimulatedFrameCount++;
            return SaveFrame(commands, localInput);
        }

        private HistoryFrame SaveFrame(FrameCommands commands, PlayerMove localInput)
        {
            WorldSnapshot snapshot = world.CaptureSnapshot();
            snapshot.StateHash = WorldSnapshotHasher.Compute(snapshot);
            var saved = new HistoryFrame { Snapshot = snapshot, Commands = commands, LocalInput = localInput };
            history[snapshot.Frame % HistoryCapacity] = saved;
            return saved;
        }

        private HistoryFrame? GetHistory(long frame)
        {
            HistoryFrame? saved = history[frame % HistoryCapacity];
            return saved?.Snapshot.Frame == frame ? saved : null;
        }

        private bool CheckState(WorldSnapshot snapshot, SnapshotHash serverHash)
        {
            LastServerHash = serverHash;
            bool matches = snapshot.StateHash == serverHash;
            if (matches) LastConfirmedHash = snapshot.StateHash;
            else NeedsSnapshot = true;
            StateChecked?.Invoke(snapshot, serverHash);
            return matches;
        }

        private static bool SameCommands(FrameCommands first, FrameCommands second)
        {
            if (first.Frame != second.Frame || !first.RemovedActors.SequenceEqual(second.RemovedActors)
                || first.JoinedPlayers.Length != second.JoinedPlayers.Length || first.SpawnedActors.Length != second.SpawnedActors.Length
                || first.Moves.Length != second.Moves.Length) return false;
            for (int i = 0; i < first.JoinedPlayers.Length; i++)
                if (first.JoinedPlayers[i].PlayerId != second.JoinedPlayers[i].PlayerId
                    || first.JoinedPlayers[i].ActorId != second.JoinedPlayers[i].ActorId) return false;
            for (int i = 0; i < first.Moves.Length; i++)
            {
                PlayerMove a = first.Moves[i], b = second.Moves[i];
                if (a.PlayerId != b.PlayerId || a.MoveX != b.MoveX || a.MoveZ != b.MoveZ || a.RunPressed != b.RunPressed
                    || a.JumpSequence != b.JumpSequence) return false;
            }
            for (int i = 0; i < first.SpawnedActors.Length; i++)
            {
                ActorSnapshot a = first.SpawnedActors[i], b = second.SpawnedActors[i];
                if (a.ActorId != b.ActorId || a.ConfigKey != b.ConfigKey || a.Components.Length != b.Components.Length) return false;
                for (int j = 0; j < a.Components.Length; j++)
                    if (a.Components[j].Type != b.Components[j].Type || !a.Components[j].Data.SequenceEqual(b.Components[j].Data)) return false;
            }
            return true;
        }
    }
}
