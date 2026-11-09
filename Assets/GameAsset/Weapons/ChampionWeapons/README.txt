Link 五类代表装备素材（2026-11-09）

交付范围
  七宝匕首 ScimitarOfTheSeven：玩家Actor Weapon_Sword_052。
  碎岩巨剑 BoulderBreaker：玩家Actor Weapon_Lsword_054。
  光鳞之枪 LightscaleTrident：玩家Actor Weapon_Spear_050。
  大鹫弓 GreatEagleBow：玩家Actor Weapon_Bow_028实际引用的Weapon_Bow_028_NoScarf模型。
  七宝盾 Daybreaker：玩家Actor Weapon_Shield_037。
  配套实体：七宝匕首剑鞘、碎岩巨剑剑鞘、光鳞之枪长枪鞘、普通箭袋、普通箭。
  共10个FBX模型与对应可编辑Blender文件；15份原材质、38张原RGBA贴图。
  只使用玩家装备Actor及其有源配套，不导出贤者NPC专用武器、露珠双持或丘栗带围巾模型。

原始映射
  SourceMetadata.json保存10个Actor包SHA、ModelInfoRef、父配置合并结果、原骨架、shape及材质参数。
  大鹫弓的ModelInfoRef名字虽为Weapon_Bow_129，但该配置继承Weapon_Bow_028，并明确覆盖FmdbName=Weapon_Bow_028_NoScarf。
  因此不能只按同名文件直接选择带围巾的Weapon_Bow_028模型。
  三种近战武器的Mt_Blade_Hide是余料组合时可隐藏的实体剑刃，保留其原几何；它不是重复的贤者灵魂模型。
  原材质额外的Soul_Gn纹理是共享材质的源依赖，保留数据不代表激活该材质状态。

弓本体动作
  Animations/保存14个弓自身骨骼FBX和原始关键曲线/采样JSON，每段10根动画骨。
  Common_前缀7段来自组件显式引用的Weapon_Bow_Common_Animation；无前缀7段来自Weapon_Bow_028自身动画包。
  两套都包括Draw、Shoot、End、Equiped、Loop、Neutral、Start；Common Shoot为10源帧而028为8，Neutral分别0/1。
  某些原片段为静态姿态，0源帧使用两个相同采样键保留；Common Shoot在已采样的原素材中也是静态姿态。
  元数据保留group、sourceAnimationName、源SHA及原帧数；未闭合引擎对两套同名动画的运行选择优先级。
  这14段是弓弦/弓臂动作，不能替代Link身体的瞄准/拉弓/射击动作；人物动作由本次独立动画包提供。
  采用项目现有30源帧/秒转换约定、60Hz采样，不改变共享64Tick/s模拟。
  只导出素材，不添加Animator Controller或运行时装备逻辑。

材质与贴图边界
  SourceMaterials.json完整保留原sampler/attribute分配、shader options、常量和render infos。
  38张原TXTG全部为UNORM；SourceMetadata.textures逐张保留源格式及sRGB=false，不按Alb后缀推测。
  原法线RG和所有UV层均保留；Textures/Unity下另有供Unity标准法线预览的Z重建图。
  BC1解码额外恢复原c0<=c1且index3的透明度，避免箭羽变成不透明方片；不把RGB解码器输出的alpha255当成原透明度。
  Bindings.json中的metallic0、smoothness0.25及默认不发光均是中性预览适配，不声称恢复原版材质光照。
  当前未复刻原SPM/灵魂状态/余料组合/高分辨率材质动画；非UV0法线不会错误改接UV0。
  Source动画包中的材质或可见性动画字段若现有parser未实现，清单标为未解析并保留原BFRES，不能视为不存在。

文件与校验
  ModelInfo.json：实际导出的10模型、骨数、三角数、材质、UV层和FBX SHA。
  Bindings.json：模型与材质/贴图的稳定对应。
  WeaponAnimations.json：14个独立弓动作的来源、时长及首中末姿态。
  UnityImportPlan.json：显式导入计划，统一目标Assets/GameAsset/Weapons/ChampionWeapons。
  Sources/Actors、Sources/Models、Sources/Animations：本次原包与模型/动画输入。
  FBXValidation.json：10模型FBX回读均通过，原顶点/骨骼/材质/UV保留，位置容差10微米。
  AnimationFBXValidation.json：14动作FBX回读首中末骨姿态均通过，最大误差约4.47微米；不等同原游戏运行流程验证。
  Metadata/AttachmentMapping.json：本次独立核对的握持、背挂、鞘与箭袋源参数。

显式重新生成
  tools/runtime/research-venv/bin/python scripts/asset_extraction/prepare_champion_weapons.py
  本机macOS Blender --background --python-exit-code 1 --python scripts/asset_extraction/export_champion_weapons.py
  Blender --validate参数只执行FBX回读校验。
  Unity由scripts/asset_extraction/ImportChampionWeapons.cs显式导入；Play/构建不重新提取或导入。
