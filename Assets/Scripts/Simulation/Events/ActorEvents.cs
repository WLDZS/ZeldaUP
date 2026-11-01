using Zelda.Simulation.Actors;

namespace Zelda.Simulation.Events
{
    public readonly struct ActorCreated
    {
        public readonly ActorBase Actor;
        public ActorCreated(ActorBase actor) { Actor = actor; }
    }

    public readonly struct ActorRemoved
    {
        public readonly long ActorId;
        public ActorRemoved(long actorId) { ActorId = actorId; }
    }
}
