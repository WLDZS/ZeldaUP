namespace Zelda.Networking.Snapshots
{
    public readonly struct ComponentSnapshot
    {
        public readonly string Type;
        public readonly byte[] Data;
        public ComponentSnapshot(string type, byte[] data) { Type = type; Data = data; }
    }
}
