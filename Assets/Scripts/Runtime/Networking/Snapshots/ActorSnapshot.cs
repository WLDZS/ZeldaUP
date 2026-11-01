using System;
using System.IO;
using System.Linq;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;

namespace Zelda.Networking.Snapshots
{
    /// <summary>由配置重建 Actor，按组件类型恢复状态；创建命令可只覆盖需要设置的初始状态。</summary>
    public sealed class ActorSnapshot
    {
        public long ActorId;
        public string ConfigKey;
        public ComponentSnapshot[] Components = Array.Empty<ComponentSnapshot>();

        public ActorSnapshot(long actorId, string configKey) { ActorId = actorId; ConfigKey = configKey; }

        public static ActorSnapshot Capture(ActorBase actor)
        {
            return new ActorSnapshot(actor.Id, actor.ConfigKey)
            {
                Components = actor.Components.Ordered.OfType<IStateComp>()
                    .OrderBy(component => component.GetType().Name, StringComparer.Ordinal)
                    .Select(component =>
                    {
                        using (var stream = new MemoryStream())
                        using (var writer = new BinaryWriter(stream))
                        {
                            component.WriteState(writer);
                            writer.Flush();
                            return new ComponentSnapshot(component.GetType().Name, stream.ToArray());
                        }
                    }).ToArray()
            };
        }

        public void Restore(ActorBase actor)
        {
            foreach (ComponentSnapshot state in Components)
            {
                var component = (IStateComp)actor.Components.Ordered.First(value => value.GetType().Name == state.Type);
                using (var stream = new MemoryStream(state.Data, false))
                using (var reader = new BinaryReader(stream))
                {
                    component.ReadState(reader);
                    if (stream.Position != stream.Length)
                        throw new InvalidDataException($"组件状态长度不匹配：{state.Type}");
                }
            }
        }
    }
}
