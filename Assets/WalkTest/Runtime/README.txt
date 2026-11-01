行走测试归档：旧角色运行时代码职责

运行时脚本统一位于 Assets/WalkTest/Runtime/；编辑器工具位于
Assets/WalkTest/Editor/ 和 Assets/Scripts/Editor/Link/。

采用从原包确认的 Actor 组合、Brain / Scheduler / Action 分层和动画 Blackboard
边界，映射到当前 Unity 测试项目。类名和 Unity 执行方式属于本项目设计；
原版 ExecutePlayerMove 的完整内部划分和物理算法仍未还原。
原包证据：工作区 work/research/OriginalArchitecture/ArchitectureEvidence.json。

组件与职责
  Player/LinkPlayer.cs
    角色入口，保存组件引用和唯一的 LinkWalkTuning 配置引用。
    按固定顺序调用各层；负责出生点、整体传送和复位，发布 Respawned 事件。

  Player/LinkPlayerBrain.cs
    默认输入源，读取键盘和手柄，生成 LinkPlayerInputFrame。
    实现 ILinkPlayerInput，输入源可以由回放、AI 或其他控制方式替换。

  Player/LinkPlayerScheduler.cs
    从输入选择 Wait / Move，计算请求速度，产出 LinkActionRequest。
    原版普通 Walk / Run 共用移动行为；当前同样由 Move 表达两种步态。
    动画控制器负责动作剪辑之间的选择与混合。

  Physics/LinkWalkMotor.cs
    接收动作请求、世界方向和朝向数值，执行加减速、重力、碰撞与位移。
    返回 LinkMotionState，速度来自 CharacterController 实际发生的位移。
    可通过 Init(profile) 和 Execute(...) 单独驱动。

  Animation/LinkAnimationBlackboard.cs
    从输入方向、朝向和实际运动结果生成方向差、速度、转弯目标和播放倍率。
    保留已核对的原版方向差包角、小角度归零及低幅度输入保持规则。
    使用具名的强类型参数，动画消费者只读取这些值。

  Animation/LinkPlayerAnimation.cs
    将 Blackboard 写入 Animator；使用实际移动方向平滑更新模型朝向。
    骨骼倾斜由原始转弯动作和统一混合树产生。

  Camera/LinkWalkCameraInput.cs
    读取视角输入，控制 Cinemachine 的环绕目标与距离。
    通过 Inspector 中指定的 LinkPlayer 订阅 Respawned，复位时重置视角。

  Player/LinkPlayerState.cs    输入接口、输入帧、动作请求、运动结果的数据契约。
  Input/LinkStickFilter.cs    输入端共用的径向死区与摇杆响应曲线。
  Settings/LinkWalkTuning.cs  纯配置数据，Inspector 参数和现有资源 GUID 保留。
  Scene/LinkWalkSession.cs   测试场景的不限帧与后台运行设置。
  UI/LinkWalkHud.cs          测试场景的操作提示与角色速度显示。

每帧流程（仅 LinkPlayer 调度移动与动画）
  1. input.Read() -> 输入帧。
  2. scheduler.Select(input) -> Wait / Move 与目标速度。
  3. 转换为相对相机的世界方向，Blackboard 记录转身前的方向差。
  4. motor.Execute(...) -> 本帧实际位移与落地结果。
  5. animation.UpdateFacing(...) -> 按实际位移更新模型朝向。
  6. Blackboard 记录运动结果，animation.Apply(...) 写入 Animator。
  7. 处理输入中的复位请求或掉落复位。

输入替换
  实现 ILinkPlayerInput.Read()，返回 LinkPlayerInputFrame。
  运行时调用 player.SetInputSource(source)；传 null 恢复默认键盘与手柄。
  也可在 LinkPlayer 的 Input Source 槽指定实现该接口的 MonoBehaviour。
  输入帧 Move 使用相对 Camera Basis 的二维方向；Run 表达数字输入的跑步请求，
  Analog 表达按输入幅度选择步态，RespawnPressed 表达本帧复位请求。

后续扩展位置
  新输入设备或回放：实现输入接口。
  跳跃、攀爬等新行为：增加动作请求与 Scheduler 的选择规则，再接执行逻辑。
  新动画、转身表现：扩展 Blackboard、动画组件和 Animator 资源。
  碰撞、重力与移动响应：修改 Motor。
  视角规则：修改 Camera；角色复位通过事件连接。

验证
  output/WalkTest/Architecture/Parity.json：相同输入、固定 60 Hz 的 450 帧
  前后对比，检查位置、速度、身体朝向、方向差、转弯权重、播放倍率和相机复位。
  Assets/WalkTest/Validation/TurningValidation.json：实际操作、转向姿势、
  输入源替换、恢复硬件输入，以及脱离输入和 Animator 的独立 Motor 验证。
