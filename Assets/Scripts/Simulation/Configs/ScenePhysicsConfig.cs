using System;

namespace Zelda.Simulation.Configs
{
    /// <summary>编辑器导出的场景静态盒，中心和旋转均为世界坐标；运行时只读取定点数据。</summary>
    [Serializable]
    public sealed class ScenePhysicsConfig
    {
        public string ActorConfigKey = "Actors/SceneBox.json";
        public BoxColliderConfig[] Boxes = Array.Empty<BoxColliderConfig>();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(ActorConfigKey) || Boxes == null)
                throw new ArgumentException("场景碰撞配置缺少 Actor 配置标识或盒子列表。");
            foreach (BoxColliderConfig box in Boxes)
            {
                if (box == null) throw new ArgumentException("场景碰撞配置包含空盒子。");
                box.Validate();
            }
        }
    }
}
