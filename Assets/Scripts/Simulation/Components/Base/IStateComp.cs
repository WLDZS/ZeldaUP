using System.IO;

namespace Zelda.Simulation.Components
{
    /// <summary>组件的确定性运行时状态；配置、缓存引用和本地待上报输入不写入快照。</summary>
    public interface IStateComp
    {
        void WriteState(BinaryWriter writer);
        void ReadState(BinaryReader reader);
    }
}
