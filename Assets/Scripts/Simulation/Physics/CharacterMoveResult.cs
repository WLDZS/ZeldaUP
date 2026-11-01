using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    [Flags]
    public enum CharacterCollisionFlags : byte { None = 0, Sides = 1, Above = 2, Below = 4 }

    public readonly struct CharacterMoveResult
    {
        public readonly FixVector3 Displacement, Recovery, GroundNormal;
        public readonly CharacterCollisionFlags Flags;
        public readonly long GroundActorId;
        public readonly bool IsGrounded, IterationLimit;
        public CharacterMoveResult(FixVector3 displacement, FixVector3 recovery, FixVector3 groundNormal,
            CharacterCollisionFlags flags, long groundActorId, bool grounded, bool iterationLimit)
        {
            Displacement = displacement; Recovery = recovery; GroundNormal = groundNormal;
            Flags = flags; GroundActorId = groundActorId; IsGrounded = grounded; IterationLimit = iterationLimit;
        }
    }

    public readonly struct PhysicsBox
    {
        public readonly long ActorId;
        public readonly BoxShape Shape;
        public PhysicsBox(long actorId, BoxShape shape) { ActorId = actorId; Shape = shape; }
    }
}
