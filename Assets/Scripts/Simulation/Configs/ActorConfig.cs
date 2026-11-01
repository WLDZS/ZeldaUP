#nullable enable
using System;
using System.Collections.Generic;
using Zelda.Simulation.Components;

namespace Zelda.Simulation.Configs
{
    /// <summary>描述一个 Actor 的组件装配列表，不保存运行时状态。</summary>
    [Serializable]
    public class ActorConfig
    {
        /// <summary>选择 ActorMgr 工厂表中的类，与配置文件名（例如 Player）分开。</summary>
        public string ClassName = "GameActor";

        public List<ComponentConfig> Components = new();

        /// <summary>配置编辑、预览热更新与 Actor 装配共用的物理参数和组合约束。</summary>
        public void ValidatePhysics()
        {
            if (Components == null) throw new ArgumentException("配置缺少组件列表。");
            ComponentConfig? box = null, capsule = null, controller = null;
            foreach (ComponentConfig component in Components)
            {
                if (component == null) throw new ArgumentException("配置中存在空组件。");
                if (component.Type == nameof(BoxColliderComponent))
                {
                    (component.BoxCollider ?? new BoxColliderConfig()).Validate();
                    box = component;
                }
                else if (component.Type == nameof(CapsuleColliderComponent))
                {
                    (component.CapsuleCollider ?? new CapsuleColliderConfig()).Validate();
                    capsule = component;
                }
                else if (component.Type == nameof(CharacterControllerComponent))
                {
                    (component.CharacterController ?? new CharacterControllerConfig()).Validate();
                    controller = component;
                }
            }

            if (controller == null) return;
            if (box != null) throw new ArgumentException("角色控制器与静态 Box 应分别放在不同 Actor。");
            if (capsule == null) throw new ArgumentException("角色控制器需要胶囊碰撞体。");
            if ((controller.CharacterController ?? new CharacterControllerConfig()).StepOffsetRaw
                >= (capsule.CapsuleCollider ?? new CapsuleColliderConfig()).HeightRaw)
                throw new ArgumentException("台阶高度必须小于胶囊总高度。");
        }
    }
}
