单手剑身体动画素材集

这套素材覆盖原始动画目录中161个身体单手剑动作（Sword / SwordNoShield，排除双手大剑Lsword和Face_面部片段），并收录原AS确认依赖的102个通用下身、锁定、蹲行、蓄力移动和坡面上身片段。
已有普通四连段及其他通用动作通过Catalog.json引用，避免复制已导入资产。
本次只导入动作素材，原版完整状态机、输入缓冲、攻击判定、装备挂接、动画层和骨骼遮罩需要后续装配。

主要入口
OneHandSword/Equip/Equip_Sword_On_Natural.anim：站立拔剑。
OneHandSword/Equip/Equip_Sword_On_Run.anim：跑步拔剑。
OneHandSword/Equip/Equip_Sword_Off_Natural.anim：站立收剑。
OneHandSword/Equip/Equip_Sword_Off_Run.anim：跑步收剑。
同目录还有Lockon、Squat、Build、NoGuard等原始分支。
OneHandSword/Attack/Dash/Sword_Attack_Dash.anim：跑步中起手攻击的原地版。
OneHandSword/Attack/Dash/RootMotion/Sword_Attack_DashRootMotion.anim：保留原始位移的跑攻版。
原有普通连段：Attack/MasterSword/Attack01→Attack02→Attack03→Attack04，另有Advance及RootMotion。

其他动作
Attack/Charged与Charge：蓄力起手、保持和释放。
Attack/Aerial：跳跃／下落攻击及落地。
Attack/FlurryRush：闪避后连打。
Attack/Blunt：单手钝器分支。
Attack/SneakStrike、Attack/Horse、Attack/Rodeo、Attack/Step：其他攻击场景。
Guard、LockOnIdle、Throw、Tired：防御、锁定、投掷和疲劳。
MoveUpper、CrouchUpper、JumpUpper、ReferencePose：上身层和姿态。
Shared/：原AS组合所需的通用下身和移动片段。
其余BuildPickup、SageWaterSkill、MenuPose、SelfCameraPose等按源动作单独分组。
完整源名、循环标记、原始帧数、静态标记和实际资产路径见Metadata/OneHandSword/Catalog.json。

源数据与时序
保留完整FSKA源曲线。转换沿用项目的30源帧/秒基准，60Hz采样，与逻辑64Tick/s无关。
拔剑片段原长32帧；收剑片段原长24帧，但所查原AS常将收剑截到13～14帧。这次没有裁剪素材，不能把完整片段时长直接当作原版状态持续时间。
WeaponDrawn在拔剑源frame0；WeaponHold在收剑frame4。原事件数据见OriginalMapping.json；Unity动画中未自动加入游戏事件。
CutDash选用Sword_Attack_Dash（33源帧），该叶节点没有WeaponDrawn，不能据此推导必须先播完完整拔剑再攻击。
原AS倍率、起止帧和遮罩控制均保留在研究元数据，不烘焙成另一套动作速度。
有Root水平移动的动作另保留RootMotion版；没有水平位移则共用同一片段，不制造重复.anim。
原地版只固定源Root的X/Z，保留Y与转向；尚未配置Animator自动驱动角色移动。

姿态与分层
零帧源是静态姿态，按1个60Hz间隔保存两份相同姿态，保留source_frame_count=0。
部分正长度片段同样是恒定姿态，均在Catalog及Info标记staticPose/static_pose。
Upper片段保留完整骨骼源数据，需要用原版相应骨骼遮罩叠加到下身动作；不能将其单独播放的姿态理解为完整持剑跑。
Equip_Sword_On_Run / Off_Run同样需要配合跑步下层，片段本身并不是全身跑步循环。
拔剑片段源首帧已经抬手到肩后，随后抽出放下，这是源数据姿态，不是遗漏起始帧。
持剑跑的原AS组合为通用Nml_Move_*加Sword_Move_Run_Upper；无盾分支可只覆盖右臂。
Extinction是燃烧武器的灭火动作（FireExtinguish事件），不是断剑或消失。
NoGuard不等同于NoShield；Equip_ShieldSword_On的具体分支也不能仅凭名字解释成左右手同时拔剑盾。
原AS路径只保留已查数据关联，未恢复原生调度函数，不能直接当作完整游戏状态机。

资源位置与复现
Unity片段：Assets/GameAsset/Characters/Link/Animations/Clips/OneHandSword/。
索引及研究元数据：Assets/GameAsset/Characters/Link/Metadata/OneHandSword/。
外部采样、FBX及校验：工作区output/Link/Animations/OneHandSword/。
scripts/asset_extraction/prepare_link_sword_set.py → export_link_sword_set.py → ImportPlans。
仅显式执行导入时生成，不在Play或构建时自动重导。
