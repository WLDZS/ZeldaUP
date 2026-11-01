#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Events;
using Zelda.Simulation.Physics;
using Zelda.Networking.Snapshots;

namespace Zelda.Simulation.World
{
    /// <summary>世界 Actor 的归属、快照和玩家输入；对象编号及生命周期由 BaseProcMgr 管理。</summary>
    public sealed class SimulationWorld
    {
        private readonly SortedDictionary<long, long> players = new SortedDictionary<long, long>();
        private readonly IReadOnlyDictionary<string, ActorConfig> configs;
        private readonly long localPlayerId;

        public long Frame { get; private set; }
        /// <summary>恢复和重放期间仅屏蔽表现层订阅；模拟事件仍照常发布。</summary>
        public bool IsReplaying { get; set; }
        public IReadOnlyDictionary<long, long> Players => players;
        public IEnumerable<ActorBase> Actors => BaseProcMgr.Ins.Objects.OfType<ActorBase>().Where(actor => actor.World == this);
        public long LocalActorId => players.TryGetValue(localPlayerId, out long id) ? id : 0;
        public EventBus Events { get; } = new EventBus();
        public PhysicsWorld Physics { get; }

        public SimulationWorld(IReadOnlyDictionary<string, ActorConfig> configs, long localPlayerId = 0)
        {
            this.configs = configs;
            this.localPlayerId = localPlayerId;
            Physics = new PhysicsWorld(this);
        }

        public ActorBase GetActor(long id)
        {
            if (BaseProcMgr.Ins.TryGet(id, out var value) && value is ActorBase actor && actor.World == this) return actor;
            throw new KeyNotFoundException($"当前世界中没有 Actor {id}。");
        }

        public void Step(FrameCommands commands)
        {
            if (commands.Frame != Frame + 1)
                throw new InvalidOperationException($"期望第 {Frame + 1} 帧，收到 {commands.Frame}。");
            foreach (long id in commands.RemovedActors) BaseProcMgr.Ins.Destroy(GetActor(id).Id);
            foreach (PlayerBinding player in commands.JoinedPlayers) players.Add(player.PlayerId, player.ActorId);
            SpawnActors(commands.SpawnedActors);
            if (commands.Moves.Length != players.Count)
                throw new InvalidOperationException("帧命令必须包含全部玩家的输入。");

            int index = 0;
            foreach (var pair in players)
            {
                PlayerMove input = commands.Moves[index++];
                if (input.PlayerId != pair.Key)
                    throw new InvalidOperationException("帧输入必须与玩家控制关系对应。");
                GetActor(pair.Value).Components.Get<InputBlackboardComponent>()!.SetMove(input.MoveX, input.MoveZ, input.RunPressed);
            }
            BaseProcMgr.Ins.Simulate(commands.Frame, RootProc.Ins.FixedDeltaTime);
            Frame = commands.Frame;
        }

        /// <summary>房间启动时，将已量化的场景盒子通过现有 Actor 创建与快照路径装入世界。</summary>
        public ActorBase[] SpawnSceneColliders(ScenePhysicsConfig scene)
        {
            scene.Validate();
            var snapshots = new ActorSnapshot[scene.Boxes.Length];
            for (int i = 0; i < snapshots.Length; i++)
            {
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    scene.Boxes[i].Write(writer);
                    writer.Flush();
                    snapshots[i] = new ActorSnapshot(BaseProcMgr.Ins.AllocateId(), scene.ActorConfigKey)
                    {
                        Components = new[] { new ComponentSnapshot(nameof(BoxColliderComponent), stream.ToArray()) }
                    };
                }
            }
            return SpawnActors(snapshots);
        }

        /// <summary>先创建整批 Actor，再恢复状态并通知 View，使对象之间可以按编号互相引用。</summary>
        public ActorBase[] SpawnActors(params ActorSnapshot[] snapshots)
        {
            var actors = new ActorBase[snapshots.Length];
            for (int i = 0; i < snapshots.Length; i++)
                actors[i] = CreateActor(snapshots[i]);
            for (int i = 0; i < snapshots.Length; i++) snapshots[i].Restore(actors[i]);
            foreach (ActorBase actor in actors) Events.Publish(new ActorCreated(actor));
            return actors;
        }

        private ActorBase CreateActor(ActorSnapshot state)
        {
            ActorBase actor = ActorMgr.Ins.Create(configs[state.ConfigKey],
                LocalActorId != 0 && state.ActorId == LocalActorId, state.ActorId, state.ConfigKey, this);
            actor.Removed = () =>
            {
                foreach (long playerId in players.Where(pair => pair.Value == actor.Id).Select(pair => pair.Key).ToArray())
                    players.Remove(playerId);
                Events.Publish(new ActorRemoved(actor.Id));
            };
            return actor;
        }

        public WorldSnapshot CaptureSnapshot()
        {
            return new WorldSnapshot
            {
                Frame = Frame, TickRate = RootProc.Ins.TickRate, LastProcId = BaseProcMgr.Ins.LastId,
                Actors = Actors.Select(ActorSnapshot.Capture).ToArray(),
                Players = players.Select(pair => new PlayerBinding(pair.Key, pair.Value)).ToArray()
            };
        }

        public void RestoreSnapshot(WorldSnapshot snapshot)
        {
            // 同编号、同配置的对象保留实例及本地待上报输入，避免回滚反复拆装 View。
            var states = snapshot.Actors.ToDictionary(state => state.ActorId);
            foreach (ActorBase actor in Actors.ToArray())
                if (!states.TryGetValue(actor.Id, out ActorSnapshot? state) || state.ConfigKey != actor.ConfigKey)
                    BaseProcMgr.Ins.Destroy(actor.Id);

            players.Clear();
            BaseProcMgr.Ins.RestoreLastId(snapshot.LastProcId);
            foreach (PlayerBinding player in snapshot.Players) players.Add(player.PlayerId, player.ActorId);
            Frame = snapshot.Frame;
            var actors = Actors.ToDictionary(actor => actor.Id);
            var created = new List<ActorBase>();
            foreach (ActorSnapshot state in snapshot.Actors)
                if (!actors.ContainsKey(state.ActorId))
                {
                    ActorBase actor = CreateActor(state);
                    actors.Add(actor.Id, actor);
                    created.Add(actor);
                }
            foreach (ActorSnapshot state in snapshot.Actors) state.Restore(actors[state.ActorId]);
            foreach (ActorBase actor in created) Events.Publish(new ActorCreated(actor));
        }

        public void Clear()
        {
            foreach (long id in Actors.Select(actor => actor.Id).ToArray()) BaseProcMgr.Ins.Destroy(id);
            players.Clear();
            Frame = 0;
        }
    }
}
