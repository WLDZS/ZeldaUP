#nullable enable
using System;

namespace Zelda.Simulation.Configs
{
    /// <summary>一个组件的装配声明及初始配置，不保存运行时状态。</summary>
    [Serializable]
    public class ComponentConfig
    {
        public string Type = "";

        /// <summary>客户端专用组件，例如本地输入采集；服务器装配时应跳过。</summary>
        public bool ClientOnly;

        /// <summary>仅 MovementComponent 使用；旧配置未提供时采用默认速度。</summary>
        public MovementComponentConfig? Movement;

        /// <summary>仅 PlayerComponent 使用；包含移动等玩家参数。</summary>
        public PlayerComponentConfig? Player;

        /// <summary>仅 PrefabComp 使用，由 Unity 表现层解析资源标识。</summary>
        public PrefabCompConfig? Prefab;

        public BoxColliderConfig? BoxCollider;
        public CapsuleColliderConfig? CapsuleCollider;
        public CharacterControllerConfig? CharacterController;
    }
}
