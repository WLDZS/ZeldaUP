大师之剑普通攻击素材

大师之剑 Weapon_Sword_070 使用 SmallSword 普攻动画。
主连段：Attack01 → Attack02 → Attack03 → Attack04。
Attack01 = Sword_Attack_S1，源长度 21 帧，当前转换基准 0.700000 秒。
Attack02 = Sword_Attack_S2，源长度 20 帧，当前转换基准 0.666667 秒。
Attack03 = Sword_Attack_S3，源长度 20 帧，当前转换基准 0.666667 秒。
Attack04 = Sword_Attack_SF，源长度 33 帧，当前转换基准 1.100000 秒。
第四段对应 SF；CutS4 是长枪分支，不是单手剑第四段。

根目录：四段原地版，固定 Root 的源 X/Z，保留 Y 和转向曲线。
RootMotion/：保留全部原始根位移曲线的四段备份。
Advance/：相同四段的接近目标变体；原版按 DistanceToAttackTarget 混合，不是第五到第八段。
Advance/RootMotion/：接近变体的原始位移版。

全部独立 .anim，60 Hz 采样，非循环，绑定现有 Link Generic 骨架。
帧数按项目现有源时间基准 30 帧/秒转换；它不是逻辑模拟的 64 Tick/s。
保留完整源片段，没有按攻击判定或取消窗口裁切。
源 AS 第一段（含 Advance）明确配置约 1.15 播放倍率，未烘焙进片段。
其余选中动画叶节点没有独立 FrameController；这不代表已确认完整运行时倍率恒为 1。
后续实际连段节奏仍需要 Animator 过渡、播放倍率和逻辑窗口配合。

这次只导入动画素材；没有接入输入、攻击判定、控制器、SO 或网络协议。
RootMotion 文件保留骨骼位移曲线，尚未配置 Animator 自动驱动角色位移。

来源：Model/Player_Animation.anim.bfres.zs。
项目元数据：Assets/GameAsset/Characters/Link/Metadata/AdditionalAnimations/Attack/MasterSword/。
原始映射与事件节点：该元数据目录下 OriginalMapping.json。
外部完整采样、FBX、Blender 动作库和校验报告：工作区 output/Link/Animations/MasterSword/。
重复提取：scripts/asset_extraction/prepare_link_attacks.py → export_link_attacks.py → ImportPlan.json。
