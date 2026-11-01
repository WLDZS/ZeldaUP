using System.IO;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Components
{
    [ActorComponent("胶囊碰撞体", Description = "世界 Y 轴胶囊，总高度包含两端半球；供角色控制器使用。",
        Dependencies = new[] { typeof(TransformComponent) })]
    public sealed class CapsuleColliderComponent : GameCompBase, IConfigurableComp, IStateComp
#if ZELDA_CLIENT
        , IPhysicsDebugDrawable
#endif
    {
        private TransformComponent transform = null!;
        private CapsuleColliderConfig config = new CapsuleColliderConfig();
        public CapsuleShape Shape => config.CreateShape(transform.Position);
        public CapsuleColliderConfig Configuration => config.Clone();
        public void ApplyConfig(ComponentConfig component)
        {
            CapsuleColliderConfig value = (component.CapsuleCollider ?? new CapsuleColliderConfig()).Clone();
            value.Validate(); config = value;
        }
        public override void PostInit(ActorBase actor) => transform = actor.Components.Get<TransformComponent>()!;
#if ZELDA_CLIENT
        public void OnDraw(IPhysicsDebugDraw draw) => draw.Capsule(Shape, 0xFFCF54FF);
#endif

        public void WriteState(BinaryWriter writer) => config.Write(writer);
        public void ReadState(BinaryReader reader) => config = CapsuleColliderConfig.Read(reader);
    }
}
