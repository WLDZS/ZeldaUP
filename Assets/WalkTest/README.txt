林克行走测试（归档）

归档范围
  Runtime/ 保存旧行走测试的运行时代码；Editor/ 保存测试场景构建工具。
  Prefabs/Link_Player.prefab 是行走测试专用预制体，继续保留在本目录。
  这些代码仅作为旧测试参考，新架构在 Assets/Scripts/ 中独立设计。
  模型、动画、动画控制器、通用角色预制体与其他素材均保持原路径和内容。
  归档保留原有命名空间、脚本 GUID 与运行行为，测试场景仍可打开。

开始
  打开 Scenes/LinkWalkTest.unity，点击 Play。
  菜单 Tools > Link > Open walking test scene 也可以打开。
  WASD / 方向键 / 手柄左摇杆：相对相机方向移动。
  左右 Shift + WASD：跑步。松开 Shift 恢复走路；只按 Shift 不移动。
  手柄左摇杆小幅走路、推满跑步；Shift 仅作为用户指定的键盘映射。
  单击游戏画面后移动鼠标，或按住鼠标右键：环绕视角。
  手柄右摇杆：环绕视角。滚轮：缩放。Esc：释放鼠标。R：复位。

目录
  Scenes/       行走测试场景，含 1 m 棋盘网格、15 cm 台阶、缓坡和障碍。
  运行时脚本    Assets/WalkTest/Runtime/，包含移动、输入、动画、相机和 HUD。
  Settings/     LinkWalkTuning.asset，集中管理手感参数。
  动画资源      统一存放在 Assets/Characters/Link/Animations/Clips/ 与 Controller/。
  Prefabs/      Link_Player.prefab，可移动的角色与碰撞胶囊。
  Materials/    测试场景材质和斜坡网格。
  UI/           TextMesh Pro 字体、材质和着色器资源。
  Textures/     Kenney 的灰色棋盘网格原图、CC0 许可与来源校验。
  编辑器脚本    Assets/WalkTest/Editor/，包含场景构建工具。
  Validation/   在当前 Unity 编辑器实际进入 Play 后的验证结果。
  林克原模型与骨骼动画统一引用 Assets/Characters/Link/，不重复复制网格。

相机与输入
  已由 Package Manager 安装 com.unity.cinemachine 6.6.0，依赖已锁定。
  Main Camera 使用 CinemachineBrain，跟随使用 CinemachineCamera 与
  CinemachineThirdPersonFollow；遮挡由 Cinemachine 自带避障处理。
  角色朝向与相机环绕方向分开，采用相机方向的输入和径向摇杆死区。
  使用项目已有的新 Input System；移动脚本不依赖旧 Input Manager。

手感参数
  配置：Settings/LinkWalkTuning.asset。
  walkSpeed / runSpeed                  约 1.575048 / 5.555551 m/s（换算参考值）
  acceleration                         12 m/s²
  braking                              18 m/s²
  reversalAcceleration                 22 m/s²
  turnSmoothTime                       0.075 s
  maxTurnSpeed                         1080 °/s
  pivotAngle / pivotSpeedMultiplier    110° / 0.45
  stickDeadZone / analogResponsePower  0.14 / 1.25
  startBlendSeconds / stopBlendSeconds 0.10 s / 0.12 s
  gravity / groundStickSpeed           24 m/s² / 2 m/s
  terminalFallSpeed                     40 m/s（向下速度上限）
  stepHeight / slopeLimit              0.28 m / 45°
  minimumPlaybackRate / maximumPlaybackRate  0.08 / 2.5
  cameraDistance / cameraFieldOfView    4.2 m / 52°

  修改方式
    在 Project 中选中 Settings/LinkWalkTuning.asset，直接修改 Inspector 中的参数。
    修改 walkSpeed/runSpeed 或起步/停止混合时间后，停止 Play，执行
    Tools > Link > Apply movement tuning，再进入 Play 比较。
    此菜单只同步 Animator 的走跑阈值与过渡时间，不需要重建测试场景。
    加减速、输入曲线、转向、重力、动画倍率范围、视角灵敏度可在 Play 中调试。
    碰撞坡限/台阶、相机初始距离/阻尼/FOV 在重新进入 Play 时应用。
    SO 资产在 Play 中的修改可能保留到停止后，请记下需要还原的值。

  参数关系
    输入幅度 -> 死区过滤 -> 响应指数 -> 目标速度。
    键盘普通移动使用 walkSpeed，Shift 使用 runSpeed；手柄依据 analogWalkLimit
    从 0 到 walkSpeed、再到 runSpeed 连续插值。
    输入方向与身体朝向超过 pivotAngle 时，目标速度乘 pivotSpeedMultiplier。
    当前水平速度向目标速度靠近，每个 Tick 的变化量上限为响应强度 × deltaTime。
    反向优先使用 reversalAcceleration；降速使用 braking；其余使用 acceleration。
    碰撞后的实际位移 / deltaTime 反馈给动画，不把目标速度当作已经达到的速度。
    走跑动画权重 = InverseLerp(walkSpeed, runSpeed, 实际速度)。
    播放倍率 = 实际速度 / 按上述权重混合的动画参考速度，再限制到倍率上下限。
    当前在行走/跑步稳态时约得到 0.9 / 1.5 倍率；SO 中隐藏的旧 source*AnimationRate
    仅保留序列化兼容，不参与运行；原始证据仍在 OriginalLocomotion.json。
    身体朝向由实际移动方向、turnSmoothTime 和 maxTurnSpeed 控制。
    转弯动画权重由输入与身体的方向差、turnAnimationFullAngle 和阻尼控制。

  数值来源
    速度与动画参考速度来自动画根位移和选定播放周期的换算，不是已核实的原版物理速度。
    方向差最小输入与角度死区已核对原版写入路径；见 OriginalTurning.json。
    加速12、制动18、反向22、重力24及其他手感调试值是现有 Unity 适配，
    不能把这份可运行配置称为从原版完整提取的移动常数。

采样、帧率与来源
  Idle：原始 Nml_Wait；从原曲线以 60 Hz 求值，97 个采样点，时长 1.6 s。
  Walk：原始 Nml_Move_Walk；以 60 Hz 求值，49 个采样点，时长 0.8 s。
  变化通道保留逐帧采样，固定通道精简重复键；没有靠重复帧凑 60 Hz。
  场景运行时不限制帧率并关闭垂直同步，停止 Play 后恢复此前的帧率和垂直同步设置。

  1.40004265 m 为原始 Walk 每轮的 Root 位移。
  当前保留了此前选定的 0.8 s 周期，因此匹配步幅的速度约为 1.75 m/s。
  BFRES 动画曲线本身不能证明原游戏状态机的最终播放速率；这里沿用的
  30 源帧/秒时间基准是本项目的播放选择，不是对原版速率的测定。
  60 Hz 是重采样频率，不会自动改变动作周期或角色移动速度。

  加减速、转向、输入曲线、相机阻尼等为本项目的近似调校参数；尚未还原
  任天堂的原始移动逻辑，也没有测得完整输入延迟和所有地形行为，
  因此不能把这些参数称为“和原版一模一样”。

验证
  Validation/WalkTestValidation.json 记录真实 Play 模式中的键盘 W 输入、
  斜向速度、起停切换、停止距离、墙体、台阶、缓坡、Cinemachine 遮挡，
  以及实际推进的帧数。验证使用的虚拟键盘在结束时已移除。
  测试期内正向与斜向最大速度均约 1.7501 m/s，停止距离约 0.070 m。
  测试过程观察到 697 个实际运行帧，平均约 56.4 FPS，包含场景热身阶段；
  实际帧率取决于硬件、渲染负载和编辑器状态。

参考
  当前已安装 Cinemachine 包内的 Runtime/Components/CinemachineThirdPersonFollow.cs。
  https://docs.unity.cn/Packages/com.unity.cinemachine@3.1/manual/CinemachineThirdPersonFollow.html
  项目根目录 output/Link/Animations/ 的源曲线、采样清单与 FBX 验证结果。

棋盘网格场景更新
  已移除树木和远景球形山体，地面改为中性灰色棋盘网格。
  来源 https://kenney.nl/assets/prototype-textures，CC0-1.0。
  使用原包 PNG/Light/texture_08.png，未修改像素内容；每格对应 1 m。
  Textures/KenneyPrototype/Source.json 记录下载地址与 SHA256。
  重建场景也会保留棋盘外观，不再生成树木。
  Validation/GridAppearanceValidation.json 已验证树木数量为 0，
  网格格长为 1 m，且角色可在网格上正常落地和走路。

原版参数核对与 Shift 跑步更新
  Shift 慢走已移除，改为用户指定的 Shift 跑步。
  已提取 Nml_Move_Run，并在原包 ASB 中核对 Walk=0.9、Run=1.5。
  这两个倍率已应用到播放，Walk 的有效循环周期约 0.8889 s，Run 约 0.5333 s。
  注意这些不是所有移动参数：加减速、转向、输入死区和最终物理速度仍未核实。
  Settings/OriginalLocomotion.json 保存原始节点证据与未确认列表。
  详见项目根目录 output/WalkTest/OriginalControlsResearch.txt。
  Validation/InputMappingValidation.json 记录键盘左右 Shift 跑步、释放恢复、
  斜向速度、摇杆幅度及原版动画倍率的实际验证；旧 WalkTestValidation.json
  是上一次只有 Walk 的场景检查，不能视为当前速度或原版手感的验证。

原版转弯动画
  已接入 Walk_Curve_L180 / R180 与 Run_Curve_L180 / R180 四段原始动作，
  资源集中在 Assets/Characters/Link/Animations/Clips/，均按 60 Hz 采样。
  转向时混入相应动作，对齐方向后回到直线步态；两种步态保持相同步态相位。
  走路上身倾斜较小，跑步倾斜明显，均保留各自动画的表现。
  源轨迹与原始曲线保存在 output/Link/Animations/Turning/。
  原地版本分离 Root 水平位移和轨迹旋转，保留骨骼倾斜；Unity Loop Pose
  修正原始转弯动作部分关节的循环姿势差。
  可执行 Tools > Link > Reimport animation clips from source folder 重新导入。
  已核对 main 的普通输入写入路径：方向差包角至 ±π、小于约 1° 时归零，
  输入幅度 <=0.05 时保留上一差值，再换算为角度写入动画 Blackboard。
  Settings/OriginalTurning.json 保留原始参数、代码地址及未确认项。
  turnAnimationFullAngle=90°、turnAnimationDampingSeconds=0.05 s 为 Unity
  适配值；原生混合器和平滑计算器尚未完整还原，不能视为原版全部参数。
  Validation/TurningValidation.json 为本次姿势、循环与实际操作检查结果。
  研究说明：output/WalkTest/TurningNativeResearch.txt。

转弯倾斜的显示修正
  身体朝向改为跟随 CharacterController 本帧的实际水平位移，保留原有转向平滑。
  之前直接对齐按键目标方向，移动方向尚在改变时，方向差和倾斜权重已提前消失。
  原版转弯动作、90° 权重参考和 0.05 s 参数阻尼均保持原值。
  Validation/TurningVisibilityComparison.json 汇总正常 45°、90° 转向的修复前后
  实际骨骼倾角。根目录 output/WalkTest/ 下的 TurningVisibilityBaseline.json /
  TurningVisibilityVerified.json 保留逐帧记录，后者另含无遮挡区域的持续弧线检查。
  output/WalkTest/TurningVisibility.mp4 是当前测试场景的转向录屏。
  这个朝向与移动同步方式仍属于 Unity 适配，不代表完整原生物理控制器已还原。

资源整理
  每种动作不再附带单独的模型预制体或控制器。角色共同引用
  Assets/Characters/Link/Models/Link.fbx 和 Prefabs/Link.prefab；
  7 个 .anim 共用 Animations/Controller/Link_Locomotion.controller。
  动画源 FBX、采样信息和源验证记录留在工作区 output/Link/Animations/，
  不参与 Unity 的资源导入；重新导入工具会自动清理临时 FBX。
  资源移动保留 GUID，当前场景和 Link_Player.prefab 的引用继续有效。

角色代码职责
  Assets/WalkTest/Runtime/README.txt 说明当前的职责划分、数据流和扩展入口。
  LinkPlayer 组织 Brain -> Scheduler -> Motor -> Blackboard -> Animation 的流程。
  LinkWalkMotor 仅执行物理移动；相机订阅角色复位事件。
  输入源可通过 ILinkPlayerInput 替换，调参资源保持原有数值和 GUID。
  原版风格指已经核实的职责边界，当前移动算法仍是 Unity 适配。
  output/WalkTest/Architecture/ 保存固定步长的重构前后逐帧对比。
