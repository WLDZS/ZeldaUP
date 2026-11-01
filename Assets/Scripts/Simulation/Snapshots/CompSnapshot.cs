namespace Zelda.Simulation.Snapshots
{
    public readonly struct CompSnapshot
    {
        public readonly string Type;
        public readonly byte[] Data;
        public CompSnapshot(string type, byte[] data) { Type = type; Data = data; }
    }
}
