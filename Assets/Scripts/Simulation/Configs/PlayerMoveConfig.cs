using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Configs
{
    /// <summary>玩家配置中的移动参数；面板显示米/秒和米/秒²，JSON 保存定点原始值。</summary>
    [Serializable]
    public sealed class PlayerMoveConfig
    {
        // 初始值迁自 WalkTest/Settings/LinkWalkTuning.asset。
        public long WalkSpeedRaw = Fix64.FromDecimal(1.575048m).RawValue;
        public long RunSpeedRaw = Fix64.FromDecimal(5.5555515m).RawValue;
        public long AccelerationRaw = Fix64.FromInt(12).RawValue;
        public long BrakingRaw = Fix64.FromInt(18).RawValue;
        public long ReversalAccelerationRaw = Fix64.FromInt(22).RawValue;
        // 原版普通环境静态基准；尚未复刻动态重力与起跳修正。
        public long GravityRaw = Fix64.FromInt(29).RawValue;
        public long JumpHeightRaw = Fix64.FromDecimal(.58m).RawValue;
        public long TerminalFallSpeedRaw = Fix64.FromInt(50).RawValue;

        public PlayerMoveConfig Clone() => (PlayerMoveConfig)MemberwiseClone();

        public void Validate()
        {
            if (WalkSpeedRaw < 0 || RunSpeedRaw < 0 || AccelerationRaw <= 0
                || BrakingRaw <= 0 || ReversalAccelerationRaw <= 0 || GravityRaw < 0 || JumpHeightRaw < 0 || TerminalFallSpeedRaw <= 0)
                throw new ArgumentException("走跑速度、跳跃高度与重力不能为负，加减速度和最大下落速度必须大于零。");
        }
    }
}
