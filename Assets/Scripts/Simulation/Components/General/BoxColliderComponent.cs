using System.IO;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Physics;

namespace Zelda.Simulation.Components
{
    [ActorComponent("盒碰撞体", Description = "静态盒碰撞体，支持固定旋转；与胶囊角色控制器发生阻挡。",
        Dependencies = new[] { typeof(TransformComponent) })]
    public sealed class BoxColliderComponent : GameCompBase, IConfigurableComp, IStateComp
#if ZELDA_CLIENT
        , IPhysicsDebugDrawable
#endif
    {
        private TransformComponent transform = null!;
        private BoxColliderConfig config = new BoxColliderConfig();
        public bool Enabled => config.Enabled;
        public int Layer => config.Layer;
        public BoxShape Shape => config.CreateShape(transform.Position);
        public BoxColliderConfig Configuration => config.Clone();

        public void ApplyConfig(ComponentConfig component)
        {
            BoxColliderConfig value = (component.BoxCollider ?? new BoxColliderConfig()).Clone();
            value.Validate(); config = value;
        }
        public override void PostInit(ActorBase actor) => transform = actor.Components.Get<TransformComponent>()!;
#if ZELDA_CLIENT
        public void OnDraw(IPhysicsDebugDraw draw) { if (Enabled) draw.Box(Shape, 0x52C9FFFF); }
#endif

        public void WriteState(BinaryWriter writer) => config.Write(writer);
        public void ReadState(BinaryReader reader) => config = BoxColliderConfig.Read(reader);
    }
}
