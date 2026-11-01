using System.IO;

namespace Zelda.Networking.Snapshots
{
    /// <summary>网络快照和哈希共用的状态写入规则；对象按 ActorId、控制关系按 PlayerId 排序。</summary>
    public static class WorldSnapshotSerializer
    {
        public static void Write(BinaryWriter writer, WorldSnapshot snapshot)
        {
            writer.Write(snapshot.Frame);
            writer.Write(snapshot.TickRate);
            writer.Write(snapshot.LastProcId);
            WriteActors(writer, snapshot.Actors);
            WritePlayers(writer, snapshot.Players);
        }

        public static void WriteActors(BinaryWriter writer, ActorSnapshot[] actors)
        {
            writer.Write(actors.Length);
            foreach (ActorSnapshot actor in actors)
            {
                writer.Write(actor.ActorId);
                writer.Write(actor.ConfigKey);
                writer.Write(actor.Components.Length);
                foreach (ComponentSnapshot component in actor.Components)
                {
                    writer.Write(component.Type);
                    writer.Write(component.Data.Length);
                    writer.Write(component.Data);
                }
            }
        }

        public static void WritePlayers(BinaryWriter writer, PlayerBinding[] players)
        {
            writer.Write(players.Length);
            foreach (PlayerBinding player in players)
            {
                writer.Write(player.PlayerId);
                writer.Write(player.ActorId);
            }
        }
    }
}
