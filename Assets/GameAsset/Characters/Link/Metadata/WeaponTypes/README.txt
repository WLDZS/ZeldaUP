Link 全武器基础类型动作素材（2026-11-09）

来源与数量
  仅从原 Model/Player_Animation.anim.bfres.zs 的 Link/Player 骨架动作提取；没有使用贤者NPC动作。
  共200个原动作：双手49、长枪58、弓60、盾33。
  199个新增原地动画FBX，18个保留水平位移的参考FBX，另1个源动作复用原有Unity片段。
  FBX均为独立动画、224骨骼，无角色模型；人物模型/材质/原单手剑资源不重新导入。
  216个FBX通过原1mm/0.1度严格回导检查；BowNoArrow_Tired_Wait_St另记固定Head/Ear pre-rotation例外：绝对角约0.31度，位置仍小于1mm，Head/Ear固定偏移的跨帧漂移小于0.000035度，全骨骼动画delta最大漂移约0.000224度，Root仍逐帧严格检查。不能宣称所有FBX绝对旋转误差都小于0.1度；Unity实际网格验证另看UnityValidation记录。

覆盖范围
  双手、长枪：装备/收起、持武器待机与移动上身、普攻连段、接近攻击、冲刺、蓄力准备/保持/释放、跳跃攻击、防御/盾反、投掷、疲劳、闪避突击。
  弓：装备/收起、有箭/无箭持弓、拉弓/装箭/释放、空中方向射击、跳跃上身、蹲姿和疲劳。
  盾：装备/收起、防御/命中/破防/盾反，以及基础盾滑开始/结束/跳跃/下落/落地/转向/刹车。
  全部源动作均可在Player.root AS中定位，ActionSourceIndex.json保留原节点、FrameController、AS事件及独立Animation BAEV记录。
  Selection.json逐条记录选择/排除；马背、剧情/菜单、热冷/着火、融合Build及特殊刀/扇/法杖分支不属于本基础动作集。

使用限制
  Upper、Pose和部分Guard素材保留原来的分层轨道；没有把上身姿态伪造为完整走跑动作。
  持武器走跑应复用已有Shared/Movement等基础移动并结合原骨骼遮罩/混合；ActionSourceIndex.sharedMovement保留可追溯的共享素材引用。
  原地版本只冻结Root的源X/Z位移，保留高度、旋转和缩放；RootMotion参考文件留在output，不自动导入玩法。
  弓模型自身的弓臂/弓弦变形属于独立武器资源，本目录只含Link人体动作。
  Bow_Attack_Charge是18源帧非循环片段，地面满弓保持不是独立ChargeLoop素材；原AS控制已保留，后续状态配置需单独实现，不能直接把完整片段时长当持弓时长。
  本次只提取素材，不改Animator、动画SO、角色预制体默认装备、技能配置、逻辑或网络。
  30源帧/秒与60Hz导出采样沿用项目转换约定，素材完整时长不等于原AS状态持续时间；逻辑固定64Tick/s。

导入与产物
  Unity计划：ImportPlan.json，或ImportPlans/01.json起的8个25片段分批计划。
  通过已有AdditionalCharacterAssets.RunFromPlan显式执行，createModel=false，refreshClips=false；只新增片段，复用Link Avatar。
  Unity目录：Assets/GameAsset/Characters/Link/Animations/Clips/WeaponTypes/{TwoHanded,Spear,Bow,Shield}。
  各片段来源/采样信息由导入器保留到角色Metadata/AdditionalAnimations，GUID由Editor API维护。
  本目录Audit.json中的unityImported当前为false；最终Unity导入与行为验证以UnityValidation*.json为准。
  不自动接入游戏状态机或播放这些动作，进入Play/构建不会重新提取。

复现
  tools/runtime/research-venv/bin/python scripts/asset_extraction/prepare_link_weapon_types.py
  Blender -b --python scripts/asset_extraction/export_link_weapon_types.py
  现有SourceManifest、ExportManifest、ExpectedBoneSamples、FBXValidation、Coverage及ActionSourceIndex共同保存源数据、导出和回导验证边界。
