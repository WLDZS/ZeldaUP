using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    public readonly struct Aabb
    {
        public readonly FixVector3 Min, Max;
        public Aabb(FixVector3 min, FixVector3 max) { Min = min; Max = max; }
        public bool Overlaps(Aabb other) => Min.X <= other.Max.X && Max.X >= other.Min.X
            && Min.Y <= other.Max.Y && Max.Y >= other.Min.Y && Min.Z <= other.Max.Z && Max.Z >= other.Min.Z;

        public Aabb Swept(FixVector3 displacement) => new Aabb(
            new FixVector3(PhysicsMath.Min(Min.X, Min.X + displacement.X), PhysicsMath.Min(Min.Y, Min.Y + displacement.Y),
                PhysicsMath.Min(Min.Z, Min.Z + displacement.Z)),
            new FixVector3(PhysicsMath.Max(Max.X, Max.X + displacement.X), PhysicsMath.Max(Max.Y, Max.Y + displacement.Y),
                PhysicsMath.Max(Max.Z, Max.Z + displacement.Z)));
    }
}
