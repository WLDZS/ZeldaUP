#nullable enable
using System.Collections.Generic;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.World;

namespace Zelda.Simulation.Physics
{
    /// <summary>复用世界的 Actor 索引，不保存第二套对象生命周期或权威位置。首版查询静态 Box。</summary>
    public sealed class PhysicsWorld
    {
        private readonly SimulationWorld world;
        private readonly List<PhysicsBox> boxes = new List<PhysicsBox>();
        public PhysicsWorld(SimulationWorld world) { this.world = world; }

        public CharacterMoveResult Move(long ownerId, CapsuleShape capsule, FixVector3 displacement,
            CharacterControllerConfig config, bool wasGrounded)
        {
            boxes.Clear();
            foreach (var actor in world.Actors)
            {
                if (actor.Id == ownerId) continue;
                BoxColliderComponent? box = actor.Components.Get<BoxColliderComponent>();
                if (box != null && box.Enabled && (config.CollisionMask & (1u << box.Layer)) != 0)
                    boxes.Add(new PhysicsBox(actor.Id, box.Shape));
            }
            return CharacterControllerSolver.Move(capsule, displacement, boxes, config, wasGrounded);
        }
    }
}
