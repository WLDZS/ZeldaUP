using System;

namespace Zelda.Simulation.Configs
{
    /// <summary>玩家组件的配置，按用途组织玩家参数。</summary>
    [Serializable]
    public sealed class PlayerComponentConfig
    {
        public PlayerMovementConfig Movement = new PlayerMovementConfig();
    }
}
