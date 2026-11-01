#if ZELDA_CLIENT
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    /// <summary>客户端调试绘制后端，颜色为 0xRRGGBBAA；服务器不编译此接口。</summary>
    public interface IPhysicsDebugDraw
    {
        void Box(BoxShape shape, uint rgba);
        void Capsule(CapsuleShape shape, uint rgba);
        void Line(FixVector3 from, FixVector3 to, uint rgba);
    }

    public interface IPhysicsDebugDrawable
    {
        void OnDraw(IPhysicsDebugDraw draw);
    }
}
#endif
