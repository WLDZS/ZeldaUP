using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Configs
{
    /// <summary>移动参数；编辑器显示米/秒，文件保存量化后的 Q32.32 原始值。</summary>
    [Serializable]
    public sealed class MovementComponentConfig
    {
        public const long DefaultSpeedRaw = 5L * Fix64.Scale;

        public long SpeedRaw = DefaultSpeedRaw;

        public Fix64 GetSpeed()
        {
            if (SpeedRaw < 0)
                throw new ArgumentOutOfRangeException(nameof(SpeedRaw), "移动速度不能小于零。");

            return Fix64.FromRaw(SpeedRaw);
        }
    }
}
