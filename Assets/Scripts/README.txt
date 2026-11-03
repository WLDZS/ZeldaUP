代码约定
  项目统一使用 64 Tick/s，逻辑固定步长为 1/64 秒；回归验证只运行 64 Tick。
  Actor 和组件依赖在装配边界检查；PostInit、ActorView.Init 直接获取已装配的必需组件。
  注册表直接使用 Dictionary.Add 拒绝重复键，不重复 ContainsKey 或 TryGetValue 再抛异常。
  动画配置在编辑器中检查，运行时绑定直接读取；协议字段在解码边界检查，模拟不重复检查相同的数值范围。
  保留设备缺失、对象未绑定/已释放、断线清理等真实状态分支，以及外部数据和数学运算的有效性检查。

代码目录约定

共享的 Simulation/ 与 Protocol/ 位于 LockstepServer/shared/Runtime；Core/、Math/、Components/ 等模拟层短路径相对该目录内的 Simulation。
本工程 Assets/Scripts 下保留 Runtime/ 与 Editor/，共享源码通过 com.zelda.shared 本地包引用。

Simulation/：客户端与服务器共用的纯 C# 确定性模拟代码。
  Core/       纯 C# Singleton。
  Math/       定点数、向量和旋转。
  Physics/    碰撞形状、查询与角色控制器求解。
  Actors/     GameActor、BaseProcMgr 与 ActorMgr。
    Base/     BaseProc、ActorBase 与 SystemBaseProc，沿用现有基类分组。
  Components/ GameCompBase、ActorCompSet 与 CompFactory 保留在根目录。
    Interface/ IActorComp、IConfigurableComp、ISimulatedComp 与 ISnapshotComp。
    Attribute/ ActorCompAttribute。
    Common/   TransformComp、MoveComp 与 PrefabComp。
    Player/   PlayerComp、PlayerMoveComp、InputStateComp 与 PlayerMoveState。
    Physics/  BoxColliderComp、CapsuleColliderComp 与 CharacterControllerComp。
  Configs/    根目录保留 ActorConfig、CompConfig，描述 Actor 与组件装配，不保存运行时实例。
    Common/   MoveConfig 与 PrefabConfig。
    Player/   PlayerConfig 与 PlayerMoveConfig。
    Physics/  BoxColliderConfig、CapsuleColliderConfig、CharacterControllerConfig 与 ScenePhysicsConfig。
  Commands/   FrameCommands 与 PlayerMove，保存逐逻辑帧消费的命令，不读取设备。
  Events/     类型化事件总线与模拟生命周期、Actor 事件。
  World/      SimulationWorld 与固定 64 Tick/s 时钟 RootProc。
  Prediction/ ClientPrediction 与 PredictionLeadController；命名空间 Zelda.Simulation.Prediction。
  Snapshots/  Actor/组件/世界状态、序列化与哈希；命名空间 Zelda.Simulation.Snapshots。

Protocol/：两端共用的消息类型、编解码与配置指纹，不依赖 Unity 或 KCP。

Runtime/：依赖 Unity 的客户端适配与表现代码。
  Core/       Unity 模拟启动入口 RootProcMono。
  Configs/    Resources 配置资源清单与运行时读取。
  Input/      设备采集、相机输入黑板与玩家输入转换。
  Camera/     摄像机绑定与 Cinemachine 视角控制。
  Networking/ KCP 连接、消息收发、预测运行适配、网络面板与失步报告。
                 编辑器通过 Tools/Zelda/弱网模拟设置最低实测 RTT（0～5000ms，0 关闭）。
                 WeakNetworkKcpClient在原始Pong到达时扣除对应Ping实际注入的等待，估计自然RTT，将目标差额分配到收发两个方向。
                 Pong 数据包必须等到原 Ping 时间加目标 RTT 才交给 KCP，业务数据也延迟，不修改统计值。
                 网络本身超过目标时不再补延迟；初次测量前保守延迟，可能暂时偏高。RTT 约每秒更新。
                 运行中可调整；收发保持顺序，关闭后释放待收/待发数据，断线也清除测量记录。设置按工程保存在本机EditorPrefs。
                 只在 Unity 编辑器生效，客户端构建仍直接使用 KcpClient。
  Physics/    离线物理预览、预览会话与 Gizmos 绘制适配。
  View/       ActorView、PositionView、PlayerView 与 ActorViews；ActorViewTimeline 保存远端玩家确认状态的播放缓冲，Animation/ 保存动画绑定、配置和播放状态。

Editor/：仅编辑器使用的工具。
  Configs/    Actor 配置窗口与物理配置编辑。
  Catalogs/   ConfigCatalog、PrefabCatalog 的 Play/构建前生成。
  Physics/    物理 Inspector、场景碰撞导出与测试场景生成。
  Characters/ 角色资源导入、设置与姿态验证。
  Animation/  动画配置 Inspector 与动画导入工具。
  Networking/ 弱网模拟设置窗口。

依赖方向
  Runtime -> Simulation；Editor 可以读取 Unity 场景并导出模拟数据。
  Simulation 不依赖 Runtime、UnityEngine、UnityEditor、KCP 或 MonoBehaviour。
  LockstepServer/shared/Runtime/Zelda.Simulation.asmdef 编译共享模拟与协议，使用 noEngineReferences 避免无意引用 Unity 类型。
  Actor 组件属于共享 Simulation，两端按配置装配；客户端输入与表现位于 Runtime，服务端网络与会话位于 src/Networking。
  逻辑位置以 Simulation 状态为准；Transform 是输出，不能成为下一帧模拟输入。
  编辑器把浮点配置统一量化后导出；运行时读取相同的逻辑数据。

表现层位置同步
  Runtime/View/ActorView.cs：继承 MonoBehaviour，Init(ActorBase actor) 关联逻辑 Actor。
  Runtime/View/PositionView.cs：继承 ActorView；Init 缓存 TransformComp 并立即同步位置。
  后续 LateUpdate 将逻辑位置转换为 Vector3，让当前显示位置向最新逻辑位置插值靠近。
  Inspector 的“位置平滑时间（秒）”默认 0.04；越小越跟手，0 表示直接同步。
  插值比例为 1 - exp(-unscaledDeltaTime / smoothTime)，按经过时间调整，减少画面帧率变化的影响。
  这是逐帧跟随平滑，没有额外的位置队列；同一 Update 补算多帧时，以最新逻辑位置为目标。
  Init 与重新启用时立即对齐；传送等需要跳过平滑的情况可调用 SnapToLogic()。
  尚未绑定 Actor 时不更新；显示结果不写回模拟层，不改变固定步长，不处理旋转和缩放。
  本地玩家与非玩家 Actor 跟随当前预测状态；远端玩家的位置、朝向、速度、接地与动画输入共同读取 ActorViewTimeline 的确认历史。普通回滚原位恢复组件，不重建存活 Actor/View，不调用 SnapToLogic。
  GameClient 通过 StateChecked 收集哈希相符的确认快照；ActorViews 将远端玩家状态交给时间线，每个画面推进一次。远端保留 2 Tick（31.25ms）插值，不在同帧回放时跳到预测头；本地不增加此缓冲。
  时间线复用共享组件的 ReadSnapshot 解析器，不手写状态字节偏移，不登记额外 Actor；浮点仅用于表现。常态按原速播放，积压超过 8 帧时以 1.05 倍追赶，最多缓存 64 个未来样本。完整快照恢复会清空旧时间线，以新基准重新开始。
  远端 PositionView 直接采用时间线已经插值的位置，不再叠加本地 0.04 秒的位置平滑。
  权威确认长时间没有前进时，最多保留 9999 Tick（约156.23秒）未确认预测；达到上限暂停新增预测，网络与恢复继续处理。
  GameClient 创建玩家表现对象后，遍历其 ActorView 调用 Init(actor)。
  玩家预制体根对象使用 PlayerView，并由 RequireComponent 保证存在 PositionView。
  这些脚本只在 Unity 中使用，不复制到 .NET 服务器。

空格跳跃
  PlayerInputReader 每次采到 Player/Jump 按下时增加自己持有的 jumpSequence；同一画面补算多帧复用该序号，尚未产生 Tick 时也保留这次按下。
  模拟保存 JumpSequence 和已消费序号；只在地面接受新的起跳请求，空中请求立即消费，按住不会落地连跳。
  PlayerMoveConfig 默认重力 29、跳高 0.58 米，采用原版普通环境的静态基准；尚未复刻动态重力与环境起跳修正，不能视为原版全部运行时参数。起跳速度使用定点 Sqrt(2 * Gravity * JumpHeight) 计算。
  PlayerMoveComp 管理竖直速度，接地时由控制器探地贴地，起跳和腾空时积分重力；CharacterControllerComp.Move 负责扫掠、顶头与落地，预测和回放使用同一路径。
  AnimatorPlayer 在起跳边沿发送一次 Jump Trigger，锁定离地速度和前脚选段，落地入口锁定当前脚姿势及是否有移动输入；Controller 负责混合与状态切换。
  Jump 在到达顶点或播放至 85% 时进入 JumpFallStart，避免末帧停顿；JumpFallStart/Loop 与普通坠落 FallStart/Loop 使用相同片段、不同混合时间。跳后 0.15/0.30 秒，普通坠落 0.05/0.15 秒，是 Unity 适配值，不是已确认的原版时间单位换算。
  Land/LandMove 根据落地时的移动意图使用停止落地或落地接移动，站立、左右脚跑跳及六种落地片段均由 SO 的槽位映射绑定；动作播放不随空中实时速度改变。
  Clips/Jump/InPlace 下十一个播放副本固定 Link_Rig/Root 位置到 Idle 基准，源片段保留；由本次编辑器脚本生成，不在 Play 或构建时重复生成。
  原版来源及时间基准限制见 output/Link/Animations/Additional/README.txt、work/research/OriginalJump/AnimationEvidence.json 与 NativeEvidence.md；本轮适配记录见 work/validation/jump_refine/Summary.json。

玩家走跑动画
  Runtime/View/Animation/PlayerAnimView.cs 是 Actor 到表现的绑定入口，读取 PlayerMoveComp.Velocity、PlayerComp 的走跑速度与 InputStateComp 的当前模拟方向。
  挂在 LinkPlayer.prefab 根对象，Animator 和模型朝向节点引用子物体 Link；CameraTarget 是独立节点。
  Runtime/View/Animation/CharacterAnimSet.cs 是统一动画 SO，保存基础 Animator Controller、片段替换及动画参考速度、播放倍率、起停阈值和转弯表现参数。
  林克配置为 GameAsset/Characters/Link/Animations/LinkAnimationSet.asset，已经绑定到玩家预制体；旧 LocomotionAnimationSettings 已迁入此配置。
  Runtime/View/Animation/PlayerAnimState.cs 保存每个角色独立的起停滞回与转向平滑状态，计算 Speed、PlaybackRate、Turn 与模型朝向。
  Runtime/View/Animation/AnimatorPlayer.cs 为每个角色创建独立 AnimatorOverrideController，一次性批量绑定片段，逐帧只提交参数。
  SO 与基础 Controller 作为只读共享资源；播放进度、当前参数和覆盖控制器属于角色实例。PlayerAnimView 实现 IDisposable，表现集合在销毁实例前显式释放，OnDestroy 也复用同一清理入口。
  相同 Animator/配置重复 Init 时复用覆盖控制器并刷新片段，重置该角色的表现状态；不逐帧重新覆盖或重播动画。
  这些类型全部属于客户端 Runtime，不装配成 Simulation 组件，也不进入服务器配置指纹。
  Editor/Animation/AnimationImportUtility 统一角色导入的常量曲线压缩与骨架路径匹配，Link 和其他角色导入入口复用；只有执行既有重导入工具时才更新动画资源。
  ActorViews 通过已有 ActorView.Init 流程绑定本地与远端玩家，动画表现由 Runtime 负责。
  Init 直接缓存 Actor 已装配的组件，并立即采用快照恢复后的速度和朝向；远端玩家优先读取与位置同步的确认表现状态。Update 的执行顺序为 100，在 GameClient 后写入参数。
  IsMoving 根据实际水平速度并使用起停滞回判断；Speed 为实际 m/s；PlaybackRate 为速度除以走跑权重插值后的动画参考速度。
  Turn 由模拟采用方向 MoveX/MoveZ 与模型朝向的角差产生，正值左转、负值右转；不直接读取设备采样。
  模型朝向平滑跟随 TransformComp.Rotation 的完整三维旋转；玩家移动组件按实际水平速度更新旋转，停止后保留。快照绑定时立即对齐，静止时也继续完成三维旋转平滑。
  当前原始 WalkTurn 片段的上身倾斜很轻，明显压重心主要来自 RunTurn 片段；需要更夸张的慢走倾斜时在动画 SO 中替换对应片段。
  关闭 Root Motion，使用 Animator Normal 更新；不回写逻辑位置、速度或输入，不修改角色根节点与 CameraTarget 的旋转。
  继续使用 Link_Locomotion.controller；其 Walk 状态包含走跑与左右转向混合树。参数持续更新，不逐帧重播状态。
  Controller 继续独占状态切换条件、过渡时间、层和混合树；不在代码或 SO 中再维护第二套跳转表。
  Controller 参数约定：IsMoving(bool)、Speed(float，m/s)、PlaybackRate(float)、Turn(float，左正右负)。
  现有 WalkRunBlend.asset 的 Speed 阈值为 1.575048 / 5.5555515 m/s，与 Player.json 默认走跑速度一致。
  调整逻辑走跑速度时应同步核对混合树阈值，使走跑权重与 PlaybackRate 参考速度插值一致；动画参考速度由动作本身决定。
  动画按画面时间播放，各客户端循环步态相位可不同；网络停帧时暂保留最后的移动表现，动作逻辑时序留待后续实现。
  编辑模式行为验证：unity command script run --file ../scripts/validation/PlayerAnimationChecks.cs --entry PlayerAnimationChecks.Run。
  转弯骨骼与混合权重验证：unity command script run --file ../scripts/validation/PlayerTurningChecks.cs --entry PlayerTurningChecks.Run。

动画配置使用
  Project 右键 Create > Zelda > 角色动画配置，选择基础 Animator Controller 后自动生成全部片段槽位，包含嵌套混合树中的片段。
  Editor/Animation/CharacterAnimSetEditor.cs 沿用 IMGUI 检查器：左侧原片段只读，右侧拖入要使用的 AnimationClip；留空时使用原片段。
  更新 Controller 中的片段后点击“同步控制器动画槽位”；仍存在的槽位保留已有替换，新增槽位默认使用原片段。
  同一原片段在 Controller 中多处引用时共用一个槽位；需要分别替换时，在 Controller 中使用不同的原片段资产。
  原片段按 Unity 对象引用匹配，不依赖字符串名称。配置验证拒绝空/重复/缺失/外来槽位、Legacy 片段和无效表现数值。
  复制动画 SO 可制作另一套角色动作，再赋给该角色 PlayerAnimView；替换片段需要与角色骨架兼容，循环设置在 AnimationClip 中维护。
  新增动作仍需在 Controller 中加入相应状态和过渡，并由角色逻辑提供对应状态；本次仅实现既有待机、走跑与转弯，未增加攻击或跳跃逻辑。

本地玩家与摄像机
  Runtime/View/PlayerView.cs 保存 CameraTarget 引用，在预制体 Inspector 中拖入摄像机环绕节点。
  GameClient.LocalPlayerView 保存本地玩家的 View；所有 View 完成 Init 后发布 LocalPlayerViewChanged。
  本地玩家移除时先发布 null，再销毁 View；远端玩家创建、移除不改变该属性，也不触发该事件。
  CameraRig 在 Inspector 中引用同场景的 GameClient；OnEnable 订阅事件，并立即读取当前 LocalPlayerView。
  因而相机先启用、玩家先创建，或相机重新启用，都使用同一条绑定流程。
  CameraMgr 接收 PlayerView.CameraTarget，绑定 Cinemachine 的 Follow/LookAt；离开或相机停用时清空。
  场景保留一份 CameraRig 和 PlayerInputReader；玩家预制体不负责创建相机或采集鼠标视角输入。

手机移动摇杆
  GameAsset/UI/Mobile/MobileControls.prefab 是左下角的 uGUI 摇杆，已放入 sandBox001 场景。
  场景中的 EventSystem 使用 InputSystemUIInputModule，绑定已有 InputSystem_Actions 的 UI 动作。
  Input System 自带的 OnScreenStick 输出到 <Gamepad>/leftStick，沿用 Player/Move 的已有绑定。
  后续由 PlayerInputReader 按摄像机方向转换为世界定点方向，返回 PlayerMove 供预测和上报；键盘与服务器协议沿用原逻辑。
  摇杆当前只控制方向，推杆幅度不改变现有走路速度；松手归零，移动组件按现有减速参数停下。
  Runtime/Input/MobileControls.cs 负责手机显示、安全区域适配，以及失焦/切后台时归零。
  手机端显示；编辑器默认开启“编辑器预览”，可用鼠标拖动；桌面构建隐藏触屏控件。
  PlayerInputReader 屏蔽从 UI 开始的鼠标拖拽对镜头的影响，拖出摇杆区域也会持续屏蔽到松手。
  外观、左下角偏移与大小可在预制体中调整；拖动范围由 OnScreenStick 的 Movement Range 设置。

联机调试面板
  Runtime/Networking/NetworkDebugPanel.cs 使用原生 OnGUI/GUILayout，挂在 GameClient 的同一个对象上。
  默认显示在左上角，F3 显示/隐藏；Inspector 可以调整位置和界面缩放，不需要 Canvas 或 UGUI。
  FPS、最慢画面帧、收帧/模拟/输入速率、应用流量和模拟耗时峰值统计最近 0.5 秒；文本每 0.5 秒刷新。
  逻辑目标频率固定为 64 Tick/s；收帧/模拟速率是本地观察到的实际帧数，不代表服务器 CPU 性能。
  帧号分别为最新收到的命令帧和本地已经完成的模拟帧，不能把最新收到帧当作服务器此刻的实时帧。
  待处理帧是 GameClient 命令队列长度；队列峰值、最长收帧间隔统计本次连接，重新启用 GameClient 时归零。
  收帧间隔以完整消息交付到 GameClient.OnData 的时刻计算，包含网络传输和 Unity 轮询的影响；快照作为初始时间点。
  RTT 读取 kcp2k 已有的可靠 Ping/Pong 往返时间，不是完整的按键到画面响应时间；未采到值时显示“采样中”。
  应用流量只统计 GameClient 收发的协议字节，不含 UDP/IP/KCP 头、心跳、ACK 和重传流量；KCP 队列单位为分段数。
  客户端更新耗时计 GameClient.Update 的收帧、权威协调、表现集合协调、输入采样与预测用时，不含渲染或 LateUpdate 的 KCP 发送。
  帧校验显示 XXH3_128bits 一致/失步状态、校验帧/次数、双方完整 32 位十六进制哈希和失步帧数；初始快照校验也计一次。
  权威协调耗时峰值统计最近 0.5 秒内单个 Update 的接收确认、必要回放与快照恢复耗时；哈希包含在更新和协调耗时内。
  面板显示确认帧、未确认预测深度/9999 Tick 上限、回滚次数/最近深度、恢复快照请求次数。模拟速率包含重放步数。
  目标深度/抖动显示自适应目标及P99-P50到达抖动；到达余量为TargetFrame-ServerFrame，<=0表示迟到，旁边显示迟到/有效反馈累计数，和世界状态失步统计分开。
  首次失步记录到 Application.persistentDataPath/DesyncLogs，控制台包含日志路径和本地完整快照；记录后请求服务器最新帧末快照恢复；恢复快照本身仍校验失败则断开。
  校验统计断开后保留，下次连接初始化时重置。面板只读取统计，不修改固定步长、队列或世界状态。

命名与文件
  文件名与主要类型名一致；目录按职责划分，不把无关代码堆到 Core/Utils。
  模拟类型按职责域使用 Zelda.Simulation.Math、Zelda.Simulation.Actors、Zelda.Simulation.Components 等命名空间。
  Actors 与其 Base 基类分组共用 Zelda.Simulation.Actors；Components 的根目录与职责分组共用 Zelda.Simulation.Components。
  Configs 按 Common、Player、Physics 归组，ActorConfig 与 CompConfig 保留在根目录；类型仍共用 Zelda.Simulation.Configs。
  Prediction 与 Snapshots 分别使用 Zelda.Simulation.Prediction、Zelda.Simulation.Snapshots。
  Unity 自动生成的 .csproj/.slnx 不作为手工配置文件修改。
  移动 Unity 资源时同时保留 .meta/GUID，优先通过 AssetDatabase 或编辑器操作。

共享源码与仓库
  LockstepServer/shared/package.json 声明 com.zelda.shared；包根为 shared，Runtime 下同级保存 Zelda.Simulation.asmdef、csc.rsp、Simulation/ 与 Protocol/。
  Unity 的包依赖为 file:../../LockstepServer/shared；服务器主项目直接编译自身仓库 shared/Runtime 下同一份源码，无需 Unity 工程。
  shared 包源码、package.json、.asmdef、csc.rsp 及全部 .meta/GUID 由 LockstepServer Git 管理；ZeldaUP Git 保存客户端代码、资源和 Packages/manifest.json、packages-lock.json。
  新机器将两仓库克隆为同一父目录下的 ZeldaUP、LockstepServer，检出配套版本后再打开 Unity；file 本地依赖不锁定服务器 Git 提交。
  共享源码只改 shared 一处并验证两端编译，不复制回 Assets 或 src；客户端设备采集仍位于 Runtime/Input。
  JSON 仍分别保存于 Assets/Resources/Configs 与 LockstepServer/Configs，修改后继续同步相对路径和内容。
  shared/Runtime/csc.rsp 与共享 asmdef 同目录，为该程序集的 Unity Editor/Player 编译定义 ZELDA_CLIENT；.NET 服务器不定义此符号。
  共享代码中的客户端绘制声明使用 #if ZELDA_CLIENT，由各端编译器选择；裁剪保留清单仍位于本工程 Assets/Scripts/Runtime/link.xml。
  服务器可独立 dotnet build/dotnet publish；客户端、服务器部署各自构建产物及运行所需资源、配置，不依赖开发机源码或本地包路径。

当前范围
  模拟层已有 Math/Fix64.cs 定点数、Math/FixVector3.cs 三维向量和 Actors 分层类型。
  已接入玩家命令同步、组件状态快照，以及纯定点胶囊角色控制器与静态 Box 碰撞。
  物理使用方式、边界和预览入口见 Simulation/Physics/README.txt。
  旧行走测试仍在 Assets/WalkTest 中，保持其自包含的归档结构。

Fix64 数值规则
  使用有符号 long 保存 Q32.32，实际值 = RawValue / 4294967296。
  默认值为零，范围 [-2147483648, 2147483648 - 2^-32]。
  乘法、除法、FromRatio、FromDecimal、ToInt 丢弃部分均向零截断。
  溢出抛出 OverflowException，除零抛出 DivideByZeroException；不静默回绕或饱和。
  FromInt(5) 创建整数；FromRatio(3, 2) 创建 1.5；FromDecimal(1.5m) 用于配置/常量。
  FromFloat 用于本地设备输入：将 Unity 浮点方向转成 Fix64，向零截断；转换完成后上报 RawValue，不在确定性模拟中使用浮点输入。
  ToFloat/ToDouble 用于表现输出；不要将浮点运算结果反馈进模拟。
  存档/协议保存 RawValue 并约定字节序；ToString 仅用于日志，不保证精确往返。
  Epsilon 只是最小表示间隔，碰撞容差需根据算法单独定义。
  核心算术不依赖 Unity、Int128、BigInteger 或浮点运算。
  Sqrt 使用整数开平方，输入必须非负，结果向下截断到最近的定点数。

FixVector3 当前范围
  readonly struct，X/Y/Z 为 Fix64；通过构造函数设置，默认值为零向量。
  支持向量加减、取反，以及向量乘除定点数。
  每个分量遵守 Fix64 的截断和溢出规则。
  LengthSquared/Length 提供长度平方与长度，中间平方遵守 Fix64 的溢出规则。
  Normalized 返回同方向的单位向量，零向量返回零；先缩放再求长度，避免极大或极小方向的平方溢出/下溢。
  归一化存在定点截断误差；PlayerMoveComp 通过 direction.Normalized 统一处理移动方向；Dot 判断反向，MoveTowards 按加速度逼近目标速度。

Actors 当前分层
  BaseProc -> ActorBase -> GameActor。
  BaseProc -> SystemBaseProc。
  BaseProcMgr 是管理器，不继承 BaseProc。
  BaseProc 提供 Id 和初始化、更新、销毁钩子；BaseProcMgr 统一调用并负责编号与对象表。
  BaseProcMgr 继承 Singleton<BaseProcMgr>，通过 BaseProcMgr.Ins 访问，构造函数私有。
  对象按编号固定顺序更新；帧内新增从下一帧更新，已销毁对象跳过。编号通过 AllocateId 统一分配。
  只有 Create(instance, id) 一个登记入口；初始化期间 Id 为 0，成功后才登记和赋号。
  TryGet(id, out instance) 查找对象，Count 返回已登记数量。
  各端必须在逻辑帧内以相同顺序创建对象；Unity 表现对象不参与分配。
  原 Actor.cs 已更名为 ActorBase.cs，类型统一使用 Zelda.Simulation.Actors 命名空间。

共享单例
  Core/Singleton.cs 保留现有全局 Singleton<T> 类型和 Ins 接口，不依赖 Unity。
  Unity 的 CameraMgr、InputMgr 与 BaseProcMgr 都使用此基类，每个 T 各有一个实例。
  Lazy<T> 仅负责单例初始化；对象管理操作仍须在单线程逻辑帧中执行。

模拟入口
  World/RootProc.cs 继承 Singleton<RootProc>，只负责全局时钟和开始/暂停。
  RootProc.Ins.TickRate 固定只读为 64，FixedDeltaTime = Fix64.FromRatio(1, TickRate)，即 1/64 秒。
  离线与联机使用相同步长；服务器不再接受 tickrate 参数，协议解码拒绝非 64 的快照。
  Start/Stop 控制开始与暂停；Advance(TimeSpan) 累计外部时间，Tick 事件提供帧号和固定步长。
  单次最多补算 8 帧，余量保留；Start 不重置帧号、对象或事件订阅。
  服务器 Program 已接入；Unity 通过 Runtime/Core/RootProcMono 驱动，场景只启用一个。
  RootProcMono.OnEnable 调用 RootProc.Start；模拟启动成功后再开始外部计时，不登记输入采集程序集。
  OnDisable 停止模拟并释放订阅；启动失败也释放订阅，若 Started 通知失败则主动停止模拟。
  外部使用 Stopwatch，不受 Unity timeScale 影响；长时间停顿也会保留待补算时间。
  NetworkDriven 模式下 Advance 不推进；GameClient 向 GetPredictionSteps 传入本地经过时间，消费预算后预测并发送输入，再调用 ConfirmFrame 登记首次完成的帧。
  GetPredictionSteps 复用 RootProc 的计时余量，不提前改变 TickCount 或发布 Tick；历史重放不消费新的本地 Tick。
  TickCount 是当前首次完成的模拟进度，不代表权威确认；确认进度由 ClientPrediction.ConfirmedFrame 保存。
  历史回放不再次调用 ConfirmFrame，也不发布旧 Tick；服务器快照重建基准并重放剩余输入后才 ResetClock。
  SimulationWorld 写入帧输入后调用 BaseProcMgr.Simulate；ActorBase 分发 ISimulatedComp，系统对象实现自身更新。

事件系统
  Events/EventBus.cs 是不依赖 Unity、Actor 或 RootProc 的通用纯 C# 事件总线，目前随共享 Simulation 程序集提供。
  RootProc.Events 用于模拟生命周期通知；SimulationWorld.Events 用于玩家创建/移除通知。总线无独立全局单例。
  Subscribe<T>(Action<T>) 与 Publish<T>(T) 使用结构体事件；订阅返回 IDisposable，模块停用时释放自己的句柄。
  同一处理器可独立订阅多次；每个句柄只移除对应订阅，可重复释放。不自动补发过去的事件。
  单线程同步派发，按订阅顺序调用泛型委托，不反射派发或 DynamicInvoke。
  每次发布使用委托快照；发布期间增加/移除订阅从下一次发布（包括嵌套发布）生效，当前快照继续完整执行直到返回或异常。
  处理器异常直接向发布者传播并中止后续调用；总线不吞异常、不启动异步任务。
  Events/SimulationEvents.cs 定义 SimulationStarting / SimulationStarted / SimulationStopped，生命周期事件只由 RootProc 发布。
  Start：暂停状态发布 Starting；成功后设置 IsRunning=true，再发布 Started。已经运行时直接返回。
  Stop：先设置 IsRunning=false，再发布 Stopped；已经暂停时直接返回，保留世界数据、帧号、时间余量与订阅。
  Starting 失败保持暂停；Started 失败时已经进入运行状态，调用方需处理故障并 Stop；Stopped 失败仍保持暂停。
  生命周期处理器内禁止重入 Start/Stop；所有生命周期通知完成前 Advance 不推进逻辑帧。
  模拟状态的订阅与发布顺序须在两端保持一致，Unity 表现订阅不修改共享模拟状态。现有 Tick 与显式调度顺序保留。
  示例：using var subscription = RootProc.Ins.Events.Subscribe<SimulationStopped>(_ => Console.WriteLine("模拟已暂停"));
  行为检查：工作区根目录执行 dotnet run --project tests/EventSystem.Tests/EventSystem.Tests.csproj。
  同一份 scripts/validation/EventSystemChecks.cs 可在 Unity 编辑模式通过 script run 调用 EventSystemChecks.Run。

逻辑组件
  Components/Interface/IActorComp.cs：声明 Init(ActorBase actor) 和 PostInit(ActorBase actor) 两个初始化阶段。
  Components/Interface/ISimulatedComp.cs：独立的模拟能力接口，声明 Simulate(Fix64 deltaTime)，不继承 IActorComp。
  Components/GameCompBase.cs：为 Init/PostInit 提供默认空实现，具体组件按需重写。
  通用、玩家和物理组件分别位于 Components/Common、Components/Player、Components/Physics；接口位于 Components/Interface，特性位于 Components/Attribute，基类、容器与 CompFactory 位于 Components 根目录。
  Components/Common/TransformComp.cs：继承 GameCompBase，保存 FixVector3 Position（默认零）和 FixQuaternion Rotation（默认 Identity）；两者均进入组件快照与哈希，Forward 由 Rotation 计算，不重复保存。
  Components/Common/MoveComp.cs：继承 GameCompBase 并实现 ISimulatedComp，保存世界空间速度 Velocity，默认为零。
  MoveComp 使用无参构造；PostInit 直接缓存工厂已装配的 TransformComp。
  Simulate(deltaTime) 按“位置 += 速度 * 固定步长”移动；在逻辑帧中传入 RootProc.Ins.FixedDeltaTime。
  SimulationWorld 每帧写入服务器确认输入，再由 BaseProcMgr 统一分发对象更新；不处理重力、碰撞或跳跃。
  PlayerComp 通过 ApplyConfig 读取 Player.Movement 配置，持有走跑速度与加减速度参数；MoveState 保存 Idle/Walk/Run 运行时状态。
  PlayerMoveComp 在 PostInit 缓存 PlayerComp、TransformComp 和 InputStateComp 的引用。
  每帧从输入黑板读取方向与 RunPressed，更新 PlayerComp.MoveState，再读取玩家组件的参数调整 Velocity 并更新 Position。
  松键减速时保留 Walk/Run，速度归零后变为 Idle；仅按跑步键而没有方向输入不会使静止玩家进入 Run。
  松键按 Braking 刹停，反向输入优先使用 ReversalAcceleration；移动组件不处理表现转向和动画；装配控制器时，坡度和台阶由控制器处理。
  Components/Player/InputStateComp.cs：只保存逻辑帧已采用的 MoveX/MoveZ（Fix64，世界水平面方向分量，范围 [-1, 1]）、RunPressed 和 JumpSequence。
  黑板通过 SetMove 写入、Clear 清空；只保存输入，不读取设备或推进位置，服务器也保留完整源码。
  Components/ActorCompSet.cs：Add 添加组件，Get<T>() 按具体类型查找，未找到返回 null。
  同一种具体类型只允许添加一次；Ordered 为只读集合视图，保留添加顺序并反映后续添加。
  ActorBase.Components 持有容器，GameActor 通过继承使用；组件实例仍可修改自身状态。
  组件装配完成后由 BaseProcMgr 初始化：先执行全部 Init，再执行全部 PostInit。
  两个阶段均按 Ordered 的添加顺序执行，当前没有拓扑排序；初始化中不增删组件。
  组件需要释放资源时实现 IDisposable；管理器销毁 Actor 时逆序 Dispose，再通知世界移除索引和 View。

Actor 输入采集
  Runtime/Input/PlayerInputReader 取得项目 InputSystem_Actions 中的 Player/Move、Player/Sprint 与 Player/Jump；空格和手柄南侧键沿用 Jump 的已有绑定。
  读取器负责设备采集、相机相对方向转换和本地 jumpSequence；InputStateComp 只保存模拟已采用值，不保存设备状态或待发送输入。
  读取器把摄像机前向投影到 XZ 平面，并据此构造正交的前/右方向；W/S 沿镜头水平前后移动，A/D 沿镜头左右移动。
  组合方向通过 Fix64.FromFloat 转成 FixVector3 并归一化，CollectMoveInput 返回包含 PlayerId、世界方向、RunPressed 与 JumpSequence 的完整 PlayerMove。
  只保留方向，不保留摇杆幅度；网络发送两个方向分量的 RawValue，两端用相同定点数通过 FixVector3.Normalized 归一化，斜向不加速。
  服务器、客户端预测与回放都通过 SetMove 将采用的命令写入 InputStateComp；WriteSnapshot 仍依次写入两个方向 RawValue、RunPressed 与 JumpSequence，状态格式不变。
  本地采集数据用于生成逐帧输入；预测使用已固定的本地样本和远端上次模拟输入，权威确认后按同帧真实命令纠正。
  历史重放只读原量化命令，不重新采样相机/设备，也不重复发送；读取器的临时状态不进入世界快照与共享状态哈希。
  CameraRig.Awake 将已有客户端引用交给同物体的 PlayerInputReader，由读取器自身启停管理本地 View 和 CollectInput 订阅。单独停用相机不解绑移动输入；服务器与远端不读取摄像机。
  Update：PlayerInputReader（-100）采集鼠标 → CameraRig（-50）更新视角 → GameClient（默认 0）处理网络和权威协调。
  随后 GameClient 调用 event Func<PlayerMove?> CollectInput，每画面取一次完整命令，再供本画面新增的多个 Tick 复用；GameClient 只调度预测和发送，不再转换方向或保存设备输入。
  读取器未绑定 Actor/View 时返回 null；与没有读取器时一样，由 GameClient 使用零方向、不跑步且沿用当前模拟 JumpSequence 的中性命令。停用、失焦或角色切换时由读取器清理尚未发送的跳跃。
  PlayerAnimView（100）读取最终模拟状态；LateUpdate 中 PositionView 平滑位置，GameClient 刷新 KCP 发送。
  InputMgr/InputBlackboard 只保存相机 LookInput，不重复采集无消费者的 WASD 移动输入。
  PlayerInputReader 挂在场景的 CameraRig 对象上，每个客户端采集一份；玩家预制体不再挂它，远端角色不会写入本地相机输入。
  玩家由 ActorMgr 装配、BaseProcMgr 初始化；读取器只返回命令，不直接写入 Actor 的输入组件。
  输入采集不实现 ISimulatedComp，不参与确定性逻辑帧的模拟。

Actor 配置
  Configs/ActorConfig.cs：保存 ClassName（默认 GameActor）和 List<CompConfig> Components，不保存实例编号。
  CompConfig 是装配声明，Type 保存组件类型标识，其余字段保存对应组件的初始配置。
  当前标识为 TransformComp、MoveComp、PlayerComp、PlayerMoveComp、InputStateComp、PrefabComp、BoxColliderComp、CapsuleColliderComp、CharacterControllerComp。
  数据使用 [Serializable] 和公共字段，Unity JsonUtility 可以直接读写，配置类不依赖 Unity。
  Position、Rotation、Velocity 和输入值属于运行时状态；移动速率 Speed 属于可调配置。
  CompConfig.Movement 使用 MoveConfig，保存 SpeedRaw（Q32.32）；默认 5 米/秒，允许零、不允许负值。
  编辑器以米/秒显示，保存时量化为整数；运行时由两端工厂直接读取原始定点值。
  Movement 参数仅对 MoveComp 生效；JsonUtility 会为其他组件补出默认内嵌对象，工厂忽略这些无关参数。
  Player.json 同时装配 PlayerComp 和 PlayerMoveComp。
  CompConfig.Player 使用 PlayerConfig；它的 Movement 字段使用 PlayerMoveConfig，保存走跑速度、加减速度、重力、跳跃高度和最大下落速度八项定点 Raw 参数。
  初始值迁自 LinkWalkTuning.asset：走路 1.575048、跑步 5.5555515 米/秒；加速 12、刹车 18、反向加速 22 米/秒²。
  Tools/Zelda/Actor 配置中选择 Player → 玩家即可编辑移动参数；编辑时克隆原值，只量化改动字段，校验通过后提交，保留其他参数及 Raw 精度。保存 JSON 后需同步两端并重新创建玩家。
  CompConfig.Prefab 使用 PrefabConfig，保存 PrefabKey 字符串；工厂将它写入 PrefabComp。
  PrefabComp 是通用组件，两端均可装配；它只保存资源标识，Unity 表现层负责查找预制体、实例化和绑定 ActorView。
  Player.json 已装配 PrefabComp，PrefabKey 指向 LinkPlayer.prefab；服务器仓库保留相同 JSON。
  配置列表保存组件装配顺序；ActorMgr 按 ClassName 调用创建委托，CompFactory 创建组件。
  客户端和服务器按同一组件列表装配；设备输入、摄像机和动画等客户端逻辑由 Runtime 独立管理。
  组件标识作为 JSON 契约维护，改名时需同步现有配置与工厂映射。

Actor 配置面板
  Unity 菜单 Tools/Zelda/Actor 配置，界面由 Editor/Configs/ActorConfigWindow.cs 的 OnGUI 绘制。
  使用 IMGUI 原生控件，组件列表采用按钮皮肤；没有 UXML/USS 文件或 UI Toolkit 绘制代码。
  使用三栏布局：左侧配置文件列表，中间组件列表，右侧选中组件的参数区。
  左侧支持搜索和切换配置；底部新建/打开，组件区底部添加/移除和上下调整顺序。
  右上角保存；更多菜单提供另存为、复制 JSON 和显示文件位置。类名与路径放在悬停提示中。
  默认保存目录 Assets/Resources/Configs/Actors；Player.json 是通过面板保存的玩家配置示例。
  顶栏“Actor 类型”选择已注册的 ClassName；Player 是配置文件名，GameActor 是实例类名。
  同类型不能重复添加，保存时检查组件依赖；编辑中的未保存修改在切换或关闭窗口时提示。
  选中 Player 的“移动”组件可编辑“速度（米/秒）”；保存后对新创建的 Actor 生效。
  添加“预制体”（G）组件后，右侧使用 Unity 对象选择框，可点击圆圈选择或从 Project 拖入预制体，选择 None 可清空。
  面板将资源 GUID 保存为 PrefabKey，重新打开时还原对象引用；保留 .meta 的移动、重命名不影响标识。
  旧的 Assets/... 路径仍可显示；新选择使用 GUID。服务器只保存字符串，不接触 Unity 对象。
  PrefabCatalogBuilder 在进入 Play 和构建前扫描 Assets/Resources/Configs/Actors 下的 JSON，将 PrefabComp 的标识解析为预制体引用。
  自动生成 Assets/Resources/ActorPrefabs.asset；表与引用的预制体随客户端打包，无需手动维护这张表。
  Runtime/View/PrefabCatalog.cs 用资源标识查找预制体；运行时不使用 AssetDatabase，服务器只保存相同标识。
  新组件实现 IActorComp（通常继承 GameCompBase），并在类上添加 [ActorComp("显示名称")]。
  Components/Attribute/ActorCompAttribute.cs 是两端共用的纯 C# 特性，声明显示名称、Description 与 Dependencies。
  依赖使用 Dependencies = new[] { typeof(TransformComp) } 声明，可声明多个依赖。
  面板用 TypeCache 自动发现带特性的具体组件，脚本重载时缓存一次；不再手工登记 Options。
  添加菜单按类型名排序，不改变 JSON 中的装配顺序；特性不负责创建实例、绑定依赖或拓扑排序。
  右侧以 Inspector 字段行展示组件的公开/私有实例字段，以及有公开 getter 的非索引实例属性。
  隐藏编译器生成的属性后备字段，Position、Velocity、MoveX/MoveZ 以属性名称显示一次。
  当前窗口编辑配置模板，没有绑定运行中的 Actor；字段和属性只读展示类型及绑定提示，不调用 getter、不保存到 JSON。
  JSON 可以复制到服务器仓库的 Configs/Actors；面板不会自动复制、提交 Git 或上传公网服务器。
  服务器使用 System.Text.Json 读取时设置 JsonSerializerOptions.IncludeFields=true。

Actor 管理与创建委托
  Actors/ActorMgr.cs 继承 Singleton<ActorMgr>，统一通过 ActorMgr.Ins 提供创建服务；不继承 BaseProc、不订阅 Tick。
  ActorMgr 只持有 Dictionary<string, Func<ActorBase>>，每个登记的类名对应一个创建委托。
  默认 Register(nameof(GameActor), () => new GameActor())；多份配置可通过相同 ClassName 复用委托。
  类名使用 StringComparer.Ordinal 精确匹配；Register 直接 Add，创建时按配置 ClassName 取出委托执行。
  原版组织依据见 work/research/OriginalArchitecture/ClassOrganization/ClassOrganizationFindings.txt；C# 创建/初始化机制是本项目适配。
  Create(config, world) 按 ClassName 取出并调用创建委托，返回 ActorBase；实际 GameActor 经 ActorBase 继承 BaseProc。
  创建前必须提供非空的所属 SimulationWorld；ActorMgr 在 Init/PostInit 前绑定 World 与 ConfigKey。
  ActorMgr 只创建和装配，随后调用 BaseProcMgr.Create 完成 Init/PostInit、编号和登记。
  创建失败不登记这个 Actor、不消耗它的编号；构造与初始化中不创建其他 Actor。各端须按相同顺序创建。
  回调须返回全新、未装配的 Actor；不缓存运行时 Actor 或组件实例。

组件反射缓存
  Components/CompFactory.cs 由 ActorMgr 持有。CompFactory.RegisterAssembly(assembly) 在启动阶段扫描一次。
  自动发现带 ActorComp 特性、实现 IActorComp 的非抽象具体类；要求公开无参构造、无泛型参数。
  缓存类型、依赖和 Func<IActorComp> 构造委托；同一程序集再次登记立即返回。
  反射获取特性、MakeGenericMethod/CreateDelegate 均只在登记阶段执行。
  装配时只按配置查表并调用缓存委托，不执行 GetTypes/GetCustomAttribute/GetConstructor/MethodInfo.Invoke。
  每次仍构造新的组件对象；原生的按槽组件布局未在本步复刻。
  新组件放入已登记程序集并添加 ActorComp 特性即可，无需修改逐组件创建清单。
  有配置的组件实现 IConfigurableComp.ApplyConfig，直接读取 CompConfig；移动组件在此读取定点速度。
  装配前检查组件依赖；装配顺序以配置为准，全部装配后统一 Init/PostInit。
  Simulation 程序集由 ActorMgr 构造时登记；需要其他组件程序集时显式调用 RegisterAssembly，同一程序集可重复登记。
  Runtime/link.xml 保留模拟组件的反射信息，避免构建裁剪移除仅通过配置引用的类型。
  注册和创建均在单线程使用，不在帧更新中动态扫描程序集。

调用示例与范围
    var actor = ActorMgr.Ins.Create(config, world);
  服务器、本地玩家与远端玩家使用同一入口，按配置装配全部组件。
  ActorMgr 接收已解析的 ActorConfig 和所属 SimulationWorld，不负责读文件、生成 GameObject、发网络消息或推进逻辑帧。
  MoveComp.SetMoveDirection(unitDirection) 按 Speed 设置 Velocity；零向量停止，调用方负责归一化。
  网络创建命令和快照通过 SimulationWorld 调用创建服务，传入服务器确定的 actorId。
  行为检查：工作区根目录执行 dotnet run --project tests/ActorFactory.Tests/ActorFactory.Tests.csproj。
  scripts/validation/ActorFactoryChecks.cs 可在 Unity 编辑模式通过 script run 调用 Run(玩家JSON路径)。
  Unity 检查会向单例登记测试类型、创建测试 Actor；完成后重载脚本域清理，再次检查前也应重载。

加入协议
  LockstepServer/shared/Runtime/Protocol 保存两端共用的消息类型与编码，不依赖 Unity 或 KCP；两端编译这份共享源码。
  KCP 连接成功后发送 JoinRequest(版本、配置哈希)，服务器校验后返回 JoinResponse(PlayerId) 和 WorldSnapshot。
  当前协议版本 14；MoveInput 包含 Sequence、TargetFrame 和 JumpSequence，类型 8 InputArrivalFeedback 回传序号、目标帧和收到时服务端帧号（25 字节），仅用于计时控制，不是采用确认。
  TransformComp 保存 Position 和三维 Rotation，帧命令/快照末尾保存 16 字节 StateHash；Comp 类型名用作配置与快照组件标识，并参与配置指纹与状态哈希。
  客户端、服务器程序及完整 Configs 目录必须一起升级；旧协议在握手时拒绝。
  快照保存所有世界 Actor 的配置标识和组件状态；玩家表仅保存控制关系。客户端先恢复完整世界，再上报输入并处理后续帧。
  JSON 源文件统一放在 Assets/Resources/Configs；服务器仍在自己的 Configs 目录维护同一份 JSON 和相对路径。
  ConfigBuildProcessor 在进入 Play 和构建前更新 Resources/ConfigCatalog.asset，只记录每个 JSON 的相对路径和 TextAsset 引用。
  Resources.LoadAll 不能提供资源的完整相对路径，因此使用这份自动清单保留路径；它不保存 JSON 文本副本或预计算指纹。
  编辑器与发布包都通过 Resources.Load<ConfigCatalog> 加载资源清单，读取 TextAsset.text，并在连接初始化时计算指纹。
  GameClient 通过同一份 ConfigCatalog 读取全部 Actors 配置，按服务器下发的 ConfigKey 创建对象。
  服务器 ConfigFingerprint.Compute(目录) 读取磁盘 JSON；两端最终都调用 Compute(相对路径与内容集合)。
  算法统一按 Ordinal 排序路径并使用 /；对文件数量、路径和内容计算 SHA256，忽略 BOM、换行差异和 .meta。
  增删改名或修改任意 JSON 都会改变指纹；各类配置使用同一套规则。
  JSON 由 Resources 随客户端打包，不额外复制到 StreamingAssets，也不生成指纹 txt。修改已安装客户端的配置仍需重新构建；没有热更新。
  加入请求使用缓存的指纹；握手通过并恢复快照后才标记已加入、上报输入和模拟。
  指纹不一致时服务器拒绝加入，不分配玩家编号、不创建 Actor；TickRate 固定为 64，快照保留该字段用于协议检查，不包含在配置指纹中。
  GameClient.PlayerId 在加入前和断开后为 0；IsJoined 表示加入结果与世界快照都已收到并恢复。
  PlayerId 是本次连接的玩家身份，不是登录账号、ConnectionId 或 Actor.Id。
  服务器在下一帧创建 Actor；老客户端执行创建命令，新客户端恢复该帧末的世界快照。

客户端连接生命周期
  GameClient 在 OnEnable 创建 KcpClient 并连接，在 OnDisable 断开并清空 PlayerId。
  初始化异常会停止连接，并在调试面板保留“初始化失败”和具体原因，避免一直显示“连接中”。
  运行中脚本重载后会重新连接并申请新的玩家编号；这不是恢复旧对局的断线重连。

通用 Actor 快照与玩家控制关系
  Commands/FrameCommands.cs：RemovedActors、SpawnedActors、JoinedPlayers 和全部受控玩家的输入；普通对象不要求玩家组件。
  Simulation/Snapshots/WorldSnapshot.cs、ActorSnapshot.cs：保存帧号、TickRate、LastProcId、全部世界 Actor，以及 PlayerId→ActorId 控制关系。
  ActorSnapshot 保存 ActorId、ConfigKey、组件类型名和状态字节；ConfigKey 是 Configs 下的相对路径，例如 Actors/Player.json。
  需要纳入快照的共享组件实现 ISnapshotComp.WriteSnapshot/ReadSnapshot；当前位置与完整三维旋转、普通/玩家移动速度、玩家移动状态和确认输入均已接入。
  静态配置、缓存引用、读取器的临时设备状态和 Unity 表现不序列化。新增需要保存和恢复状态的组件实现 ISnapshotComp 后即可纳入快照与哈希。
  shared/Runtime/Simulation/Snapshots 与协议、模拟层同属 shared/Runtime/Zelda.Simulation.asmdef 定义的 Zelda.Simulation 程序集。
  WorldSnapshotSerializer.Write 按 ActorId 排序对象、按组件类型名 Ordinal 排序状态、按 PlayerId 排序控制关系；StateHash 不参与散列。
  WorldSnapshotHasher 使用 System.IO.Hashing.XxHash128，seed=0，返回两个 ulong 组成的 SnapshotHash；Unity 6.6 直接使用内置 BCL 扩展，服务器 ThirdParty/xxHash 保留微软原版 DLL、许可证、版本与 SHA256 清单。
  服务器 Step 后每帧算一次哈希；客户端用对应历史帧比较，预测命令不同先恢复其前一帧并重放，再比较权威同帧哈希。
  普通预测错误不计为失步；权威重放后哈希仍不同才记录报告并请求快照。初始加入/重同步恢复后捕获真实状态校验。
  GameClient 保存统计，Runtime/Networking/DesyncReport 输出首次失步报告，均不进入确定性模拟。
  World/SimulationWorld.cs：Actors 从 BaseProcMgr.Objects 按编号筛选本世界对象，不另存完整对象表；Players 只保存 PlayerId→ActorId。
  世界对象通过 SpawnActors 或帧命令的 SpawnedActors 创建；快照按 World 归属收集 Actor。
  ActorMgr 在 Init/PostInit 前设置 World 和 ConfigKey；SpawnActors 先创建整批对象，再恢复状态，最后发布 ActorCreated。
  World.Clear 清理本世界全部 Actor，保留其他受管对象；房间退出由 BaseProcMgr.Clear 清理全部对象，RestoreLastId 恢复编号。
  Events/ActorEvents.cs 提供 ActorCreated(Actor) 和 ActorRemoved(ActorId)，表现对象按 ActorId 管理。
  当前每进程一个模拟世界；加入握手统一校验整个 Configs 目录中的 JSON 总指纹，通过后才允许加入。
  详细协议、运行方式和检查命令见 LockstepServer/shared/Runtime/Protocol/README.txt。

Unity 多人平移测试
  Assets/NetworkTest/LockstepMovementTest.unity：本机 127.0.0.1:17877，WASD 行走，左 Shift 跑步；可用 ParrelSync 打开同一场景。
  当前 Player.json 的 PrefabComp 使用 Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab；NetworkPlayer.prefab 保留为旧胶囊测试资源。
  场景保留一个 RootProcMono 驱动入口，GameClient 可单独放置；不要重复添加 RootProcMono。
  GameClient 通过 ConfigCatalog.ReadActorConfigs 加载全部 Actors 配置，按服务器下发的 ConfigKey 创建；Inspector 不再手选玩家 JSON。
  Runtime/View/ActorViews 订阅世界事件，从 PrefabComp 取得 GUID，通过现有 PrefabCatalog 实例化 GameObject 并绑定 ActorView；初始化失败或移除时先释放实现 IDisposable 的 View，再销毁实例，退出时释放订阅与全部 View。普通对象不要求 PlayerView。
  没有 PrefabComp 的逻辑 Actor 不创建 View；只有本地受控玩家提供 CameraTarget。
  更换外观在 Actor 配置面板中选择“预制体”；GameClient 不再单独指定 playerPrefab，避免两个入口不一致。
  sandBox001 的 GameClient 保留原有公网地址与端口；服务器 config 参数选择新玩家的默认配置。
  运行公网测试前检出配套客户端与服务器版本，并同步整个 Configs JSON 目录及相对路径；本次未部署公网服务器。
  GameClient.Update 接收网络、处理权威帧、采样输入并推进预测；LateUpdate 只刷新 KCP 发送。每个新逻辑帧生成一条固定 TargetFrame 的输入。
  每个 Update 取出本轮待处理队列中的全部权威命令，复用列表统一登记后协调一次；保留收帧队列 64 条上限，不再按新增预测的 8 Tick 预算截断登记。本批命令造成的差异只重演一次，沿途使用全部已登记权威输入，连续权威帧仍分别校验哈希。随后最多新增 8 个预测 Tick；单次历史回放最多覆盖 9999 个未确认 Tick。
  常态新增预测由客户端本地 64 Tick/s 时钟推进；收包与 RTT 变化不直接决定这一轮要追到哪一帧。
  客户端与服务器的 KCP 发送窗均为 128 段，接收窗沿用默认 128 段；避免高延迟下启动预测填满默认 32 段发送窗，导致后续有效输入排队迟到。
  首次加入从最新收帧、RTT和2Tick安全余量预热；首个KCP RTT样本前使用实际加入往返耗时，无测量才退回100ms。普通快照保留自适应统计，权威越过预测头时向前重建基准。
  PredictionLeadController匹配128槽真实发送记录，迟到输入也采样；样本按原发送时刻保留2秒，以ServerFrame-发送时本地时钟帧+2归一化，防止调高后的旧反馈重复推高目标。近期P99决定所需偏移，P99-P50表示抖动。
  校准周期、调速幅度、追赶阈值及快增决策统一由该控制器的ResetClock/GetPredictionSteps负责；RootProc只累计/消费预算并登记已完成Tick。GameClient传入100ns时间、世界帧进度和运行状态，执行输入采集、预测及网络上报，不另存一份校准状态。
  目标恶化时立即补齐100%缺口，本轮就给RootProc建立有界预算；稳定后每500ms消除当前偏移与近期P99所需偏移差值的50%，按整数向下取均值，要求调参后新发送的反馈，无新反馈不自行减小。常态时钟每秒最多校准一次且需要有效新样本，一Tick死区，误差按一秒64Tick换算为调度速率比例，最多加速5%或减速25%，大幅落后达到8Tick则向前重建预算。缩小实际超前距离时暂时少运行一些Tick，不倒退世界或改写已固定输入。
  每轮最多新增8Tick，始终P-C<=9999；触顶/等待恢复清积压，冻结期间不积欠账。反馈触发的快增也只消费可用窗口，不修改、重发旧输入，模拟步长始终1/64秒。
  权威队列最多 64 条，超过则合并为一个恢复请求；等待快照期间不累积旧帧，也不继续新增预测。
  本地窗口失焦时读取器返回中性命令，下一个新逻辑帧上报停止；已固定的历史输入不改写。远端未确认输入暂沿用上一模拟状态，权威到达后纠正。PositionView 平滑显示逻辑位置，相机跟随角色的 CameraTarget。
  编辑模式客户端回归：unity command script run --file ../scripts/validation/ClientRuntimeChecks.cs --entry ClientRuntimeChecks.Run，覆盖发送周期、真实预制体初始化失败清理、View 订阅与相机/输入独立启停；不连接网络或保存场景。

客户端预测与恢复
  shared/Runtime/Simulation/Prediction/ClientPrediction.cs（Zelda.Simulation.Prediction）是纯 C# 客户端协调器，两端编译同一份源码，服务端只用于共享验证，不驱动服务端回滚。
  保存 10000 槽帧末快照、实际执行命令和本地输入；最大预测窗口为 9999 Tick（约156.23秒），即 PredictedFrame-ConfirmedFrame<=9999。历史容量随上限增加一槽，保留回滚基准；常态目标仍由动态提前量决定。
  Receive 的批量入口先登记整批权威命令，再从最早差异之前的快照恢复，沿途使用已登记的权威命令并重新预测尚未确认部分；相同命令直接验证历史同帧哈希，缺帧不跳过连续确认。
  SnapshotRequest 只用于真正失步、历史不足或权威帧队列积压；服务器在帧末向请求者回复同帧完整快照。
  快照 K 替换旧基准，K 之后已发送输入保留原身份并本地重放，不重新上报；服务器保留已接收的未来输入。
  SimulationWorld.RestoreSnapshot 对同 ActorId/ConfigKey 原位恢复，保留 Actor 实例与表现绑定；读取器的本地计数独立于世界状态，真实增删仍由 BaseProcMgr 管理。
  恢复/重放期间模拟事件照常发布，ActorViews 暂缓表现增删，结束后 Reconcile 最终对象集合。
  服务端仍按TargetFrame消费输入，过期输入仍丢弃；动态提前量降低迟到概率，无法保证突发断网时所有输入都赶上。协议v13要求客户端、服务器程序及完整 Configs 目录一起更新。
  验证入口：python3 scripts/validation/check_lockstep.py（每组64Tick）；Unity编辑模式运行PredictionChecks.Run、PredictionTimingChecks.Run与ClientRuntimeChecks.Run。
  WeakNetworkChecks.Run使用真实UDP/KCP检查RTT下限、跨MTU顺序、热切换和断线队列清理；PhysicsEditorChecks.BoxHandleResize在临时场景检查Box单侧缩放中心/尺寸/旋转写回及Undo，无需进入Play或保存资产。
