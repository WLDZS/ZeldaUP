波克布林（普通红色，Enemy_Bokoblin_Junior）

目录：
  Models/Bokoblin.fbx：一份共享模型，包含身体、衣物、饰品和对应的初级尖角。
  Prefabs/Bokoblin.prefab：已绑定 URP 材质、共享骨架和 Animator 的预制体。
  Animations/Clips/：9 个独立 .anim；动画不再携带重复人物模型。
  Animations/Controller/Bokoblin_Actions.controller：9 个预览状态，默认 Idle。
  Materials/、Textures/：原始纹理及 URP/Lit 材质适配。
  Textures/Unity/：为 URP 单独生成的眼睛颜色与发光纹理；原始通道蒙版仍保留。
  Metadata/：模型与材质来源、动画来源哈希及导出信息。
  Settings/BokoblinMovementTuning.asset：独立移动配置 SO，含速度、转向、响应与移动动画参数。
  Settings/README.txt：字段使用方式、数值来源与尚未核实的部分。

动作：
  Idle / BattleIdle：待机 / 战斗待机。
  Walk / Run：走路 / 跑步（固定 Root X/Z，适合由移动逻辑驱动位置）。
  AttackPunch / Hit：挥拳攻击 / 受击。
  JumpStart / JumpLoop / Land：起跳 / 空中循环 / 落地。

使用：
  将 Prefabs/Bokoblin.prefab 拖入自己的场景，运行后播放 Idle。
  在 Animator 窗口查看其余动作状态；状态之间尚未配置战斗或移动逻辑。
  在 Animation 窗口对模型预览具体 .anim。
  没有附带 AI、碰撞体、武器或新的测试关卡。
  移动 SO 已准备好供后续移动驱动引用；当前预览 Animator 尚未读取这份配置。

动画与还原范围：
  全部以 60 Hz 对原始曲线求值。
  沿用当前工程的 30 源帧/秒时间约定，尚未验证原版运行时最终播放倍率。
  Walk/Run 之外保留源根骨运动；接入物理移动前需决定根运动与角色逻辑的职责。
  两根 SSC_ 辅助骨用于保留原始 Maya 缩放补偿，尤其鼻子与舌头变形，请勿直接删除。
  URP/Lit 是 Unity 显示适配，未移植原版专用着色器。

工作区源文件：output/Bokoblin/。
  Bokoblin.fbx / Bokoblin.blend：模型与可编辑共享骨架。
  Animations/Bokoblin_<名称>.fbx：仅骨架和动画。
  Walk/Run 的 _RootMotion.fbx：保留原始根位移。
  Animations/*Source.json：原始曲线与采样，便于研究。
  最终 Unity 校验见 output/AssetExpansionValidation.json。
