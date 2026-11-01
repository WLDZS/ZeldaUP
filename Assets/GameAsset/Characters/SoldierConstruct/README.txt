兵队魔像Ⅰ（Soldier Construct I / Enemy_Zonau_Robot_Junior）

目录
  Models/SoldierConstruct.fbx：身体与初级头角，共享57根骨骼；仅一份人物模型。
  Prefabs/SoldierConstruct.prefab：URP材质、Generic Avatar、Animator，默认Idle。
  Animations/Clips/：16个独立.anim，无重复模型。
  Animations/Controller/SoldierConstruct_Actions.controller：动作预览状态。
  Settings/SoldierConstructMovementTuning.asset：56项移动/物理/动画配置及16个动作引用。
  Settings/README.txt：参数关系、原版来源、时间单位和研究范围说明。
  Materials/、Textures/：11个材质、22张解码原纹理。
  Metadata/：原始资源、材质和动画来源记录；AnimationCatalog列出104条源骨骼动画。

本次动作
  Idle / BattleIdle：待机、战斗待机。
  Walk / Run：原地行走、跑步，保留纵向起伏，固定Root的X/Z位移。
  AttackPunch / AttackOneHand / AttackHorn：拳击、单手武器攻击、头角攻击。
  Hit / Death / Find：受击、死亡、发现目标。
  GuardStart / GuardLoop / GuardHit：举盾、格挡循环、格挡受击。
  AttackJumpStart / AttackJumpLoop / AttackJumpEnd：跳跃攻击三段，不是普通跳跃。

使用
  将Prefabs/SoldierConstruct.prefab拖入场景，运行后默认播放Idle。
  在Animation窗口预览.anim，或通过Animator状态播放其他动作。
  武器攻击和格挡素材只包含角色骨骼动作，没有附带武器、盾或战斗逻辑。
  当前资产没有AI或移动驱动；场景中的位置需由后续游戏逻辑控制。
  选中Settings中的SO可研究或复制配置；修改它暂时不会自动驱动预览角色。
  素材包包含SO及Assets/Scripts/Runtime/Settings/SoldierConstructMovementTuning.cs。

导出与还原范围
  原曲线按60Hz求值，保持源旋转、平移和缩放，使用30源帧/秒的导出时间约定。
  原游戏状态可能另外调整播放倍率；本次没有把这些动态倍率烘焙到动作中。
  Walk/Run的原始根位移版本另外保存在工程外的Animations/*_RootMotion.fbx。
  其他动作保留源Root运动；接入CharacterController前需明确根运动的职责。
  模型中的A/B形状是不同网格，全部保留。Junior头角按Material_Pod的完整绑定姿态装配。
  原角碰撞体明确跟踪Material_Pod；本次未追踪原生渲染装配代码。
  URP/Lit使用原贴图；能量线用原灰度/透明纹理及颜色参数作静态裁切发光适配。
  未移植原版专用shader、材质动画、动态扭曲或特效系统。

工作区文件（相对于Unity工程上一级）
  output/SoldierConstruct/SoldierConstruct.fbx、.blend：模型与可编辑源文件。
  output/SoldierConstruct/Animations/：动画独立FBX、原曲线及采样信息。
  output/SoldierConstruct/SoldierConstruct_URP.unitypackage：可导入其他URP项目的素材包。
  output/SoldierConstruct/FBXValidation.json：模型及动画FBX回读姿态检查。
  output/SoldierConstruct/UnityImportValidation.json：Unity材质、骨骼、动作采样检查。
  output/SoldierConstruct/UnityPoseValidation.json：Unity与导出源的完整骨骼矩阵比较。
  work/research/SoldierConstruct/Inventory/：Actor名称、模型引用、动作及装配依据。
  work/research/SoldierConstruct/Movement/：移动参数、行动图和动画配置的提取证据。

复现
  python3 scripts/asset_extraction/prepare_soldier_construct.py
  python3 scripts/asset_extraction/prepare_soldier_construct_animations.py
  使用项目tools/runtime下Blender运行scripts/asset_extraction/export_soldier_construct.py，
  依次传入 -- model、-- animations、-- validate。
  Unity Editor调用AdditionalCharacterAssets.RunFromPlan，传入
  work/soldier_construct/ImportPlan.json的绝对路径；随后调用CharacterPoseValidation.Run。
