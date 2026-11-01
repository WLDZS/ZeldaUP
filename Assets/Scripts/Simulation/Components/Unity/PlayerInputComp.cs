using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;

namespace Zelda.Client.Components
{
    /// <summary>仅供本地玩家使用：将设备输入转换为世界方向并写入同一个 Actor 的输入黑板。</summary>
    [ActorComp("玩家输入", Description = "转换本地输入；仅装配到本地玩家。", ClientOnly = true,
        Dependencies = new[] { typeof(InputStateComp) })]
    public class PlayerInputComp : GameCompBase
    {
        private InputStateComp _blackboard;

        public override void PostInit(ActorBase actor)
        {
            _blackboard = actor.Components.Get<InputStateComp>();
        }

        /// <summary>将输入模块采集的相机相对输入转换为世界方向，写入待上报黑板。</summary>
        /// <param name="cameraForward">摄像机环绕目标的世界前向；忽略俯仰产生的竖直分量。</param>
        public void SetInput(Vector2 move, bool runPressed, Vector3 cameraForward, bool jumpPressed = false)
        {
            Vector3 forward = new Vector3(cameraForward.x, 0f, cameraForward.z).normalized;
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 direction = right * move.x + forward * move.y;

            // Unity 输入在这里转成定点方向；之后黑板、协议和模拟都使用 Fix64。
            // 归一化只保留方向，不保留摇杆幅度；零输入仍为零向量。
            var fixedDirection = new FixVector3(Fix64.FromFloat(direction.x), Fix64.Zero,
                Fix64.FromFloat(direction.z)).Normalized;
            _blackboard.SetLocalMove(fixedDirection.X, fixedDirection.Z, runPressed);
            if (jumpPressed) _blackboard.RequestJump();
        }

        /// <summary>本地输入停用或窗口失去焦点时调用，避免保留旧的移动方向。</summary>
        public void ClearInput()
        {
            _blackboard.ClearLocalInput();
        }
    }
}
