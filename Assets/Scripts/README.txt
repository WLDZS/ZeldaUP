代码约定
  项目统一使用 64 Tick/s，逻辑固定步长为 1/64 秒。
  Actor 和组件依赖在装配边界检查；PostInit、ActorView.Init 直接获取已装配的必需组件。
  注册表直接使用 Dictionary.Add 拒绝重复键，不重复 ContainsKey 或 TryGetValue 再抛异常。
  动画配置在编辑器中检查，运行时绑定直接读取；协议字段在解码边界检查，模拟不重复检查相同的数值范围。
  保留设备缺失、对象未绑定/已释放、断线清理等真实状态分支，以及外部数据和数学运算的有效性检查。

代码目录约定

共享的 Core/、Game/、Simulation/ 与 Protocol/ 位于 LockstepServer/shared/Runtime；Core/ 指共享运行框架，Math/、Components/ 等模拟层短路径相对该目录内的 Simulation。
本工程 Assets/Scripts 下按 AOT/、Hotfix/ 与 Editor/ 分组，依然通过 com.zelda.shared 本地包引用共享源码。

Core/：BaseProc、SystemBaseProc、ProcMgr 与 RootProc；Interface/ 保存 ISimulated、IFrameUpdate、ILateFrameUpdate；StateMachine/ 保存通用 StateMachine<TState>。命名空间统一为 Zelda.Core，仍与同包中的 ActorMgr、World 等实际游戏类型协作。

Game/：GameProcess 与 GameState，命名空间 Zelda.Game；保存根下整体流程阶段，不参与确定性模拟或快照。

Simulation/：客户端与服务器共用的纯 C# 确定性模拟代码。
  Math/       定点数、向量和旋转。
  Physics/    碰撞形状、查询与角色控制器求解。
  Actors/     ActorBase、GameActor 与 ActorMgr，按当前职责平铺。
  Components/ GameCompBase、ActorCompSet 与 CompFactory 保留在根目录。
    Interface/ IActorComp、IConfigurableComp 与 ISnapshotComp。
    Attribute/ ActorCompAttribute。
    Common/   TransformComp、MoveComp、PrefabComp、SkillComp、WeaponComp、ItemComp、InventoryComp 与 CombatStateComp。
    Player/   PlayerComp、PlayerMoveComp、PlayerSkillComp、InputStateComp 与 PlayerMoveState。
    Physics/  BoxColliderComp、CapsuleColliderComp 与 CharacterControllerComp。
  Configs/    根目录保留 ActorConfig、CompConfig 与 ConfigFingerprint，负责装配配置及配置指纹，不保存运行时实例。
    Common/   MoveConfig、PrefabConfig 与 WeaponConfig/WeaponDefinition。
    Player/   PlayerConfig 与 PlayerMoveConfig。
    Physics/  BoxColliderConfig、CapsuleColliderConfig、CharacterControllerConfig 与 ScenePhysicsConfig。
  Commands/   FrameCommands 与 PlayerMove，保存逐逻辑帧消费的命令，不读取设备。
  Events/     类型化事件总线与模拟生命周期、Actor 事件。
  World/      确定性世界 SimulationWorld。
  Items/      PickupSystem，按输入序号、稳定玩家顺序与共享物理查询结算拾取。
  Prediction/ ClientPrediction 与 PredictionLeadController；命名空间 Zelda.Simulation.Prediction。
  Snapshots/  Actor/组件/世界状态、序列化与哈希；命名空间 Zelda.Simulation.Snapshots。

Protocol/：两端共用的消息类型与编解码，不依赖 Unity 或 KCP；握手只传递配置模块计算的指纹。

AOT/ 由 Zelda.AOT 编译，安装包从 ClientBoot 启动，首包使用的 URP 特性留在 Rendering/。
  Content/ 由 Zelda.AOT.Content 编译，ClientContent 管理 YooAsset 资源准备、共享配置指纹和包裹生命周期。更新页、菜单布局与触控反馈也供安装包使用。
  Boot、Login 和 Lobby 共用全屏风景与渐变毛玻璃。横屏 Boot 的检查面板在左，暖白幕布从右向左退开后依次显示字标、标题、地图和更新状态。资源检查并行进行。首次 Login 在 Boot 下方完成加载和绑定，停在暖白首帧。检查通过后，更新状态、地图、标题和字标依次淡出，风景平滑收至暖白。Login 用相同的幕布从左向右揭开风景和右侧毛玻璃，揭幕完成后再依次显示字标、标题、账号、密码和操作按钮。窄屏沿用上方风景、下方表单。MenuPanelEntrance 的 After Page Reveal 组共用页面时间线，Delay 从本页揭幕结束起算。失败重试、注册返回和后续导航沿用各自的面板动效。
Hotfix/ 统一编译为 HotUpdate。ClientBootstrap 在 DLL 加载完成后启动常驻业务并协调场景切换。
  菜单按钮和输入框共用 RoundedFill 与 RoundedOutline 九宫格。大厅风景左下角仅显示 ZELDA 字标。房间列表与创建房间的标题使用 LobbyDisplay 静态字库，玩家名称和房间名沿用大厅正文字库。房间轮询按房间 ID 保留选择，房间满员或消失时取消选择。
  登录成功并确认会话后，大厅在表单依次淡出的同时加载。激活场景时沿用登录页最后一帧的风景、磨砂轮廓和字标尺寸。毛玻璃向左展开后，账号与标题、列表、操作按钮依次显现。加载失败时在登录页恢复表单，可用已有会话重试。
  大厅注销成功或会话失效时沿用这段衔接返回登录。大厅按钮、房间列表和标题先退场，登录页的毛玻璃向右收窄后，再依次显示登录表单。注销请求失败时留在大厅，已注销但登录场景加载失败时可再次点击退出登录重试。
  Lobby/ 包含账号、HTTP 房间操作、本地阶段和大厅界面。
  Battle/ 包含单场 Unity 客户端、设备输入和呈现。
  以下战斗目录相对于 Hotfix/Battle/。
  Core/       ClientRoot 装配与 RootProcMono 驱动入口。
  Configs/    客户端角色动作调参 SO 类型。正式客户端的共享 JSON 由 ClientContent 从 BattleContent 读取，直连调试使用本地 Resources。
  Input/      设备采集、相机输入黑板与玩家输入转换。
  Camera/     摄像机绑定与 Cinemachine 视角控制。
  Networking/ KCP 连接、消息收发、预测运行适配、网络面板与失步报告。
                 网络Debug面板分为连接与延迟、时钟与性能、网络收发、预测与回滚、状态校验五组，可点击标题折叠；默认展开连接和预测组，屏幕不足时滚动。状态校验标题始终显示校验结果，最近错误保留在分组外；F3整体显隐。面板通过所属InputProc登记指针区域，点击标题或从面板开始拖拽不会触发鼠标攻击或转动镜头。
                 编辑器通过 Tools/Zelda/弱网模拟设置最低实测 RTT（0～5000ms，0 关闭）。
                 WeakNetworkKcpClient在原始Pong到达时扣除对应Ping实际注入的等待，估计自然RTT，将目标差额分配到收发两个方向。
                 Pong 数据包必须等到原 Ping 时间加目标 RTT 才交给 KCP，业务数据也延迟，不修改统计值。
                 网络本身超过目标时不再补延迟；初次测量前保守延迟，可能暂时偏高。RTT 约每秒更新。
                 运行中可调整；收发保持顺序，关闭后释放待收/待发数据，断线也清除测量记录。设置按工程保存在本机EditorPrefs。
                 只在 Unity 编辑器生效，客户端构建仍直接使用 KcpClient。
  Physics/    场景碰撞编辑数据、Actor 物理配置预览与 Gizmos 绘制适配。
  Rendering/  战斗场景草地实例绘制。Shader、材质和模型留在 GameAsset。
  View/       ActorView、PositionView、PlayerView 与 ActorViews；ActorViewTimeline 保存远端玩家确认状态的播放缓冲，Animation/ 保存动画绑定、配置和播放状态。
                 Interface/ 保存 IConfirmedActorView 与 IResettableActorView；确认快照和完整恢复重置按能力分发到 ActorView 子组件，由各表现自己管理历史和播放资源。
                 ClothPoseDriver 按配置曲线修正肩袖及身体辅助骨；ClothProxyDriver 把 MagicCloth 代理网格的模拟结果写回衣骨。
                 Effects/CueLibrary 保存 Key 到粒子预制体、音频变体、挂点及局部偏移的绑定；ActorCueView 在动画求值后播放技能提示。
                 CuePlayer 管理本地播放实例与可配置AudioChannel；同角色Voice声道互斥，武器和脚步仍可叠音。ParticleEffectPlayer 保留预制体独立声画播放，技能分开配置声画时关闭内嵌音频，避免叠音。
                 ParticleEmitterSpace 只为带发射器旋转曲线的粒子提供当前局部SRT，使已经烘入世界空间的网格顶点围绕自身旋转；不写回模拟。
                 SkillCuePlayback 复制确认帧提示并按显示游标播放；本人挥刀可预测，实际命中提示等待确认。回滚取消失效实例，完整快照不补播旧声音；循环按当前显示技能窗口恢复。
                 MovementCueView 按配置的 Animator 状态、循环相位和速度区间播放脚步，并根据显示接地状态播放起跳、落地；起跳可按速度追加人声，统一复用所属ActorCueView播放器，不反向修改共享模拟。
                 普通四连击由SwordBlurData保存原Player.wbr的210个密集样本；PlayerAnimView提供实际动画相位，ActorCueView在骨骼求值后将当前Spine_2基底交给RibbonTrail，按每层CADP宽度、窗口与偏移生成几何。编辑器预览复用同一数据与所有材质层；没有原轨迹绑定时才使用两端挂点历史。超过原结束源帧不再提交几何，不在Finish时回跳复活。命中提示的位置与朝向来源分别配置，使用共享接触信息与查询参考旋转，不从目标Body骨骼推测。
  UI/         CombatHud 绑定所属 ClientRoot，读取本人生命、体力及远端表现时间线中的生命状态；HealthBar、StaminaBar 负责显示与 DOTween 动画。

Editor/：仅编辑器使用的工具。
  Configs/    Actor 配置窗口与物理配置编辑。
  Skills/     Skill 配置窗口、整数 Tick 时间轴、连携图画布与共享 JSON 读取校验。
  Catalogs/   Play/构建前检查共享配置、导出已有场景碰撞并生成 PrefabCatalog。
  Physics/    物理 Inspector、Actor 配置预览与场景碰撞导出。
  Characters/ 角色资源导入与设置。
  Animation/  动画配置 Inspector 与动画导入工具。
  Effects/    显式调用 LinkEffectAssetBuilder.Build，将 output/Link/Effects 的离线资源导入 Assets/GameAsset/Effects/Link。
                 显式调用 LinkEffectAssetBuilder.ImportVoice，将 output/Link/Voice 的340条完整人声/口哨及动作来源索引导入 Assets/GameAsset/Characters/Link/Audio/Voice；保留原声道，供现有CueLibrary配置，不自动改变技能触发。
                 Prefabs/Attack、Movement 保存45个独立预制体，其中43个配置音效；同目录保存280条完整音效、97组纹理及材质、元数据。
                 显式调用 LinkChargeEffectSetup.Build 单独更新SwordChargeLevel1/2/3和SwordChargedSpin，保留GUID；移植原网格、顶点色、UV1、离散帧表及发射器曲线。原30源步/秒、默认尺寸比例1及旋斩EAER矩阵链已有静态证据，完整运行uniform和最终图像仍有适配边界。开始/保持阶段的原生粒子或材质链尚未确认，不自动改技能。
                 当前角色的声画与人声由CueLibrary、角色预制体和共享技能JSON绑定；普通剑命中通过LinkImpactEffectSetup按原12层记录重建，并按源ShaderIndex配置已解码的颜色/透明度公式、原RGBA纹理、UV、颜色倍率与中心偏移。原图以线性数据导入并关闭透明边缘RGB膨胀；未启用速度拉伸的层保留自身quad，避免静止时退化。
                 资源仅显式执行导入/重建时生成，进入Play或构建不会重新提取。显式调用 LinkImpactEffectSetup.Build 更新Effects/Link/Materials/Impact与Prefabs/Attack/HitSpark，保留资源GUID；原时钟、尺寸标定及部分随机/几何模式仍为适配。提取说明见output/Link/Effects/README.txt。
  Networking/ 弱网模拟设置窗口。

依赖方向
  Zelda.AOT 引用 Zelda.AOT.Content，在资源就绪后加载 HotUpdate.dll。HotUpdate 引用 Zelda.AOT.Content，并编译共享的纯 C# 模拟与协议源码。
  Editor 引用 HotUpdate，可以读取 Unity 场景并导出模拟数据。
  Actor 组件属于共享 Simulation，两端按配置装配；客户端输入与表现位于 Hotfix/Battle，服务端网络与会话位于 src/Networking。
  逻辑位置以 Simulation 状态为准；Transform 是输出，不能成为下一帧模拟输入。
  编辑器把浮点配置统一量化后导出；运行时读取相同的逻辑数据。

表现层位置同步
  Hotfix/Battle/View/ActorView.cs：继承 MonoBehaviour，Init(ActorBase actor) 关联逻辑 Actor。
  Hotfix/Battle/View/PositionView.cs：继承 ActorView；Init 缓存 TransformComp 并立即同步位置。
  后续 LateUpdate 将逻辑位置转换为 Vector3，让当前显示位置向最新逻辑位置插值靠近。
  Inspector 的“位置平滑时间（秒）”默认 0.04；越小越跟手，0 表示直接同步。
  插值比例为 1 - exp(-unscaledDeltaTime / smoothTime)，按经过时间调整，减少画面帧率变化的影响。
  这是逐帧跟随平滑，没有额外的位置队列；同一 Update 补算多帧时，以最新逻辑位置为目标。
  Init 与重新启用时立即对齐；传送等需要跳过平滑的情况可调用 SnapToLogic()。
  尚未绑定 Actor 时不更新；显示结果不写回模拟层，不改变固定步长，不处理旋转和缩放。
  本地玩家与非玩家 Actor 跟随当前模拟状态；远端玩家的位置、朝向、速度、接地、装备和技能统一读取 ActorViewTimeline 的确认历史，不用未确认命中覆盖受击表现。普通回滚原位恢复组件，不重建存活 Actor/View，不调用 SnapToLogic。
  ClientProc 通过 StateConfirmed 提供哈希相符的确认快照；ActorViews 将远端玩家状态交给时间线，由根每个画面推进一次。远端普通移动保留 2 Tick（31.25ms）确认插值；本地玩家不增加此缓冲。
  时间线复用共享组件的 ReadSnapshot 解析器，不手写状态字节偏移，不登记额外 Actor；浮点仅用于表现。常态按原速播放，积压超过 8 帧时以 1.05 倍追赶，最多缓存 64 个未来样本。完整快照恢复会清空旧时间线，以新基准重新开始。
  远端 PositionView 直接采用时间线已经插值的位置，不再叠加本地 0.04 秒的位置平滑。
  本地立即预测自身技能、位移、体力消耗和允许预测的挥剑声画；不查询未确认命中、不提前扣血、记录命中去重、死亡或打断任何目标（包含自己）。ClientPrediction 调用 World.Step(queryHits:false)，Hits 为 null 时跳过命中结算；已有权威 Hits 时仍结算并重演后续输入。
  服务器确认命中后，目标受击、击飞和技能中断进入共享状态；远端等确认显示游标到达相应帧再显示。已确认受击在本地预测世界中可继续推进。CombatStateComp 的命中帧、来源与模块编号随快照恢复，用于辨认同一次反应。
  本地角色另保留确认时间线，仅供技能动画补播。高延迟下，权威受击可能在一次重演中已经结束；尚未在画面显示过的命中按确认快照播放受击动画，位置、朝向、移动与普通技能仍用预测状态，不再次调用受击或击飞。已显示的受击按命中帧、来源和模块去重；首次快照与完整恢复的旧受击不补播。
  权威确认长时间没有前进时，最多保留 9999 Tick（约156.23秒）未确认预测；达到上限暂停新增预测，网络与恢复继续处理。
  ActorViews 创建玩家表现对象后，遍历其 ActorView 调用 Init(actor)。
  玩家预制体根对象使用 PlayerView，并由 RequireComponent 保证存在 PositionView。
  这些脚本只在 Unity 中使用，不复制到 .NET 服务器。

空格跳跃
  PlayerInputReader 采到 Player/Jump 后交给所属 InputProc 增加 jumpSequence；同一画面补算多帧复用该序号，尚未产生 Tick 时也保留这次按下。
  模拟保存 JumpSequence 和已消费序号；只在地面接受新的起跳请求，空中请求立即消费，按住不会落地连跳。
  PlayerMoveConfig 默认重力 29、跳高 0.58 米，采用原版普通环境的静态基准；尚未复刻动态重力与环境起跳修正，不能视为原版全部运行时参数。起跳速度使用定点 Sqrt(2 * Gravity * JumpHeight) 计算。
  PlayerMoveComp 管理竖直速度，接地时由控制器探地贴地，起跳和腾空时积分重力；CharacterControllerComp.Move 负责扫掠、顶头与落地，预测和回放使用同一路径。
  AnimatorPlayer 在起跳边沿发送一次 Jump Trigger，锁定离地速度和前脚选段，落地入口锁定当前脚姿势及是否有移动输入；Controller 保留普通移动、跳跃与落地的内部过渡和混合树。
  Jump 在到达顶点或播放至 85% 时进入 JumpFallStart，避免末帧停顿；JumpFallStart/Loop 与普通坠落 FallStart/Loop 使用相同片段、不同混合时间。跳后 0.15/0.30 秒，普通坠落 0.05/0.15 秒，是 Unity 适配值，不是已确认的原版时间单位换算。
  Land/LandMove 根据落地时的移动意图使用停止落地或落地接移动，站立、左右脚跑跳及六种落地片段均由 SO 的槽位映射绑定；动作播放不随空中实时速度改变。
  Clips/Jump/InPlace 下十一个播放副本固定 Link_Rig/Root 位置到 Idle 基准，源片段保留；由本次编辑器脚本生成，不在 Play 或构建时重复生成。
  原版来源及时间基准限制见 output/Link/Animations/Additional/README.txt、work/research/OriginalJump/AnimationEvidence.json 与 NativeEvidence.md；本轮适配记录见 work/validation/jump_refine/Summary.json。

玩家普通攻击
  鼠标在非 UI 区域按下、Player/Attack 绑定的手柄西键等非指针按键，以及触屏攻击按钮均经 PlayerInputReader → InputProc 增加 AttackSequence。AttackHeld 独立传递持续按压。失焦、暂停和角色切换后必须先松开旧长按。
  协议 v16 把 AttackSequence 传入逐 Tick 玩家命令，PlayerSkillComp 根据武器与上一 Tick 实际速度向动作图提交对应信号。跨无 Tick 画面保留新输入，失焦/暂停/角色更换清理未发送请求；重复沿用和回滚不会额外释放攻击。
  CharacterAnimSet.SkillAnimations 保存 Key 与原始片段，MovingMotion/AfterMovingMotion 保存可选的一维混合配方；替换片段仍使用 Clips 映射。技能编辑器的动画模块选择 AnimationKey；共享 JSON 不引用 Unity 资源对象，动作不再映射 Controller 状态。
  PlayerAnimView 本地读取预测技能和武器姿态；远端读取 ActorViewTimeline 的确认快照，通过独立 SkillComp.ReadSnapshot 解析技能，并以同一确认时间线读取武器姿态和输入。AnimatorPlayer 持有手动 PlayableGraph，基础移动由 ControllerPlayable 驱动，动作由 ClipPlayable/Mixer 直接采样；片段速度为零，进度只来自逻辑相位。PlayerAnimView 在本帧移动、装备与动作提交完后调用一次 Evaluate，LateUpdate 声画与布料读取最终骨骼。
  AnimatorPlayer 统一处理技能、受击和道具动作的进入与退出；ConfiguredActionTrack 保存仍在显示的片段与混合权重，连续打断不延长旧片段寿命，淡出完成即释放。全身动作结束或转为上身动作时，按当前显示帧的接地、移动输入和竖直速度选择 IdleState、MovingState、RisingState 或 FallingState；正常退出按 SkillExitBlendTime 混合，快照定位直接恢复。ExitUpperBody 将同片段同相位交给配置蒙版层完成收尾。
  武器表现按模拟的持刀状态切换预制体中配置的手部和收纳挂点。CharacterAnimSet 配置各动作层的 Mask、Additive、MotionLayer、持武器/技能权重；基础 Controller 保留原持武器姿态图。Link 的右臂与两节脊柱当前分别使用 1/0.125/0.25 的持武器权重，参数保存在角色 SO；大师剑原版收刀偏移保存在预制体挂点。技能动画使用原地片段，所有技能位移由共享 Move 模块和角色控制器驱动。
  持武器移动和拔刀共用WeaponMoveAmount：保留原输入幅度映射，但跑步请求必须同时满足当前显示状态没有IsStaminaExhausted。耗尽及部分恢复时即使Shift按住或摇杆满幅也停在走路侧；解除耗尽锁后恢复原映射。本地读所属CombatStateComp，远端读同一确认样本的ActorViewTimeline状态，不混用预测头；基础移动层仍按实际速度自然减速，不修改物理速度、转向、动画阈值或平滑参数。
  静止拔刀未配置 Move 锁速模块，因此可直接响应移动与转向；该技能动画绑定通过 MovingMotion/MovingLayer 配置移动时的混合配方与层，继续使用同一个技能相位，停下后也不重启拔刀。
  单手动作图包含拔刀、移动拔刀、高速收刀、跑攻和四连击；普通受击、击飞、起身由角色独立技能驱动，不属于武器图。静止收刀时第一次攻击只拔刀，高速收刀时新攻击直接跑攻。该跑攻规则按用户描述适配，尚未通过实机视频确认；来源、映射和待调参数见 work/research/OneHandSword/IntegrationNotes.txt。Hit 执行共享重叠检测并触发配置的受击 Skill。

大师剑蓄力与跳跃攻击
  蓄力准备按原AttackCombo选择：第1/3击后为_L，第2击后为S3准备并回普通保持；空闲默认普通。已有charge_start_attack_02/03/04及跑攻节点分别绑定Left/S3/Left，Left等待/等级/保持/释放沿独立配置链和既有节点快照延续；无需新增姿势协议字段。Left移动片段沿原上身遮罩预合成，S3共享普通移动Motion但保留自己的相位状态。左右释放命中及受击挂点已通过同一Profile烘焙到共享HitTracks/AnchorTracks。
  旋斩坐标需与角色MirrorX一致：源VS换轴后的位置/法线为(-qx,qz,-qy)，反转三角绕序，EAER的Y/Z取负、X保持；事件多轴旋转先按原Rz*Ry*Rx组合再转为Unity，不能直接照抄Euler分量。_L事件Delay3已证为30Hz归一化步长，普通倍率名义0.1秒；与BAEV第1帧合并后一次量化为第9Tick，保留原事件调度边界。保留RGBA8、PNG的V转换、原尺寸与无效RotateInit不消费规则。证据与验证见work/research/ChargeForms20261109及work/validation/charge_forms_20261109。
  持剑Idle按攻击直接进入蓄力准备，不先打出普通攻击；准备期松手在SwordCancel开放后回普通攻击，ready后松手才按当前等级旋斩。连段按住进入准备时，早释仍回对应普通/跑攻链的下一击；已松开的缓存点击保留直接连段。空中按攻击仍进入准备、下劈、空中循环、落地链。
  普通常规准备在原16源帧的AcceptInput开放后起计，项目64Tick/s向上量化为35Tick；三个提示为准备入口后的35 / 99 / 227 Tick，对应有效起点及其后1 / 3秒。准备前3源帧尚未开放早释出口，项目等到第7Tick再转普攻。特殊加速/装备倍率没有套用这些固定常规门槛。
  ready后用输入驱动Move模块，死区0.05、满幅0.9、完整单轴速度约1.5m/s；按相对朝向的四方向混合并保持面朝，允许侧移与倒退，不套普通跑速。MoveModule保存HadInput以便停步后跳过准备姿态，回滚不丢失此状态；移动与停步不重置等级计时。
  七个阶段片段与ChargeMovement下五个移动合成片段位于Clips/Attack/MasterSword/Special，根位置固定，无Unity AnimationEvent；全部位移仍由共享移动求解。移动合成按原上半身骨组叠加Sword_Charge_Wait四倍速，底层使用12源帧的五方向小步。MovingLoopCycles、MovingInputThreshold与AfterMovingMotion均由角色SO配置，通用播放代码不含角色或武器Key。
  CharacterAnimSet的Loop绑定与共享AnimationLoopTicks配套；AnimationLoopOffsetTicks保持等级阶段间的循环采样连续，当前等待150Tick后满级/保持阶段偏移47。MoveModule.HadInput是新增的1字节快照状态，保存准备期进入移动的事实；动画采样偏移仍是只读配置。
  特效与声音经 CueLibrary 绑定，Pitch 和 LocalScale 分别控制声音音高与预制体缩放乘数；旋斩配置换算后，最终圈尺寸为原映射的 2 / 3 / 4 / 4.5，避免和预制体已有缩放重复相乘。
  蓄力/旋斩按已核实的30归一化粒子步/秒和默认单位比例1重建；Life12为0.4秒，删除原先60步/秒与0.25缩放假设。旋斩网格换轴时，尺寸与寿命缩放同步转换Y/Z；材质曲线保留原关键帧并钳制两端，不补入0时刻常量。
  旋斩736/737按原RGBA8保存顶点颜色，避免当前Unity7000粒子路径把Float32颜色当字节解读造成偏黄和alpha丢失；材质在原UV寻址后转换PNG的V方向，数值CurveMap不翻。原变体不消费Particle RotateInit，故不再额外应用Y60度，保留原EAER曲线。既有资产及显式重建规则已同步，证据与固定帧验证见work/research/ChargedSlash20261109和work/validation/charged_slash_20261109。
  CueBinding.BasisSocket将位置挂点与变换基底分开，IgnoreAnchorScale对应去除来源缩放。旋斩取Spine_1位置、Model朝向，局部偏移不乘事件圈尺寸；升级提示保留Weapon_R完整变换。CuePlayer.Place同时用于运行时和技能预览，新空间绑定沿原Playback.Update跟随，未新增角色专用播放系统。
  新攻击使用普通大师剑基值30、原版攻击类型倍率1.0；旧四连段伤害保持原配置。击退速度沿用当前项目映射，未将原版物理Impulse当作m/s。蓄力流程及特效证据见work/research/SwordChargeParity_20261108/Findings.txt与VfxClosure.txt。
  空中跳劈起手由Move.JumpHeight配置额外上抬：原值约0.98米，按sqrt(2*g*h)重置Y速度，不与原下落速度相加。PreserveVelocity保留空中惯性，非后退且速度达到配置阈值时在入场采用约4.8米/秒；原地不会被推出。所有位移继续经共享重力与CCT求解，原地动画不写回根运动。
  起手最早20Tick后考虑下劈；持续按住时还等待LandingPredicted。该参数用Actor配置的预测时间4/30秒和半径0.3米，从Actor/root沿预测位移扫球，复用控制器阻挡层和已有胶囊-盒体扫掠。原生筛选索引0x26尚未命名；当前查询范围对应项目已支持的非传感器盒体，不声称所有原碰撞类型等价。起手保持末姿态，不重复进入或重置上抬；下劈与循环才接受接地切落地。
  落地自然收招保留62Tick；47Tick后输入幅度超过配置的0.05可经图转Idle，由Locomotion接续移动。原生先记取消窗口再在后续update接受移动，项目64Tick换算不宣称严格同帧。起手动画淡入1/30秒，下劈、循环、落地按原AS设置为0，保留原片段与末端。
  跳劈专用挥剑声在Dive第0Tick由Audio模块触发，绑定原Finish Metal四种尺寸资源；PV015三个人声变体绑定voice.attack.jump。2026-11-09的人声复核已按真实PlayerFace39把该声音从起手入口迁到Dive入口，双手/枪分别使用PV016/PV017。刀光窗口同时核对AsNode与Animation_Player两层真实BAEV，不以旧AS内嵌事件替代。原生调用链、默认重力29的范围和剩余限制见work/research/SwordJumpParity_20261108/Findings.txt与ActualBAEV.json，人声补证见work/research/MeleeVoice20261109。
  第四击绑定Attack04.anim，源为Sword_Attack_SF；原版CutSF还按DistanceToAttackTarget混合Sword_Attack_SF_Advance。当前只用基础版，未因素材核对自动新增目标距离或推进混合系统。对照见work/research/SwordJumpParity_20261108/Attack04Check.json。

近战武器拾取与类型动作
  靠近地面武器时，Player/Interact 绑定的键盘 E 或手柄北键经 PlayerInputReader → InputProc → MoveInput.InteractSequence → 共享 PickupSystem 结算。触屏拾取按钮也调用 PlayerInputReader.RequestInteract。
  X 经独立 SheathSequence 请求收刀，后续 UI 可调用 RequestSheath；三类均有自然/移动收刀片段，按源 F4 的 WeaponHold 切回背挂。协议 v34 包含独立物品实例、容器与当前装备引用，以及装备连携图、独立技能执行模式及输入消费序号，须两端配套；忙碌请求消费后不延迟触发。
  成功后移除地面 Actor，直接装备并收起新武器。ItemComp将同一个Item转入InventoryComp，WeaponComp引用当前装备ItemId；旧武器继续保留在容器，不自动丢到地上，拾取序号与实例内容均进入快照。
  sandBox001 的共享 Items 包含三个大师剑版本、七宝匕首、碎岩巨剑与光鳞之枪；弓箭与盾牌未接入拾取。
  WorldWeaponView 显示共享定点位姿；落地姿态在显式编辑器作者流程中烘焙，不使用客户端自由刚体结果决定拾取位置。碰撞导出保留已有 Items。
  角色出生无武器、无连携图，角色预制体不预埋武器模型、鞘或各武器收纳偏移。WeaponDefinition.SkillGraphKey 选择 one_handed / two_handed / spear，WeaponComp.Equip/Unequip 负责装卸图；PlayerSkillComp 统一提交 Attack/Draw/RunAttack/AirAttack/Sheath 信号，无类型前缀，不缓存旧图引用。普攻分别四/二/五段，双手蓄力持续旋转，枪蓄力按等级四/八/十二连刺。Animator 的 WeaponKind 为 Float 0/1/2。
  PlayerAnimView 按当前装备 PrefabKey 从既有 PrefabCatalog 创建唯一 EquippedWeaponView；武器资源自带鞘与收纳偏移，角色只提供 Weapon_R / Pod_A 通用骨骼。换装释放旧模型与鞘，空手不创建；远端统一读取确认时间线的 WeaponKey、WeaponPrefabKey、WeaponKind、WeaponDrawn。尸体只按骨骼路径复制死亡时当前唯一装备，空手尸体不补默认武器。
  双手/枪另启用 WeaponLeft 左臂层；所有同步武器层必须显式绑定各主状态的 OverrideMotion，只有同步索引和层权重不能证明姿态有效。SkillHitPreview 按同一武器类型过滤，实际骨矩阵与命中轨迹需一致。
  双手蓄力使用原 F9 短按回普攻、F12 就绪、持续旋转/松手/耗尽/疲劳分支；复用 CombatStateComp 的体力快照，当前两圈上限2000/每秒恢复600、非空22tick/耗尽64tick恢复延迟。技能顶层 ChargeStaminaPerSecondRaw / ChargeStaminaInitialCostRaw / SuppressStaminaRecovery 配置持续消耗、首次费用和恢复规则，WeaponComp 按就绪窗口及当前武器倍率执行并维护 ChargeTired/ChargeExhausted；角色输入组件不识别具体武器招式 Key，蓄力状态随武器组件快照恢复。Skill 面板可直接编辑这三项元数据。输入移动按幅度平方，移动收尾使用原 Root 速度样本及入口倍率，不读取 Unity 根运动反写模拟。
  Editor/Characters/MeleePickupAssetSetup.Build 显式生成装备与地面资源、写共享 Items 并重建 PrefabCatalog；BuildEquipment 只维护六件装备组件、移除角色预埋模型、配置外部预览武器并重建清单，不重做地面物理。PrefabCatalog 同时收集地面 Actor 与装备模型的 GUID。Editor/Animation/MeleeWeaponActionSetup.Build 显式维护动作绑定和裁剪片段，之后须重新烘焙命中/挂点轨迹。
  Editor/Effects/LinkMeleeCueSetup.Build 显式导入类型音效、WBR/刀光材质与枪刺，维护 CueLibrary 和按装备/速度选择的 ActorCueView.variants。源玩家枪分支禁止 WeaponBlur，只发 SpearAttack，不能因资源存在就增加枪 Ribbon；AtSound 触发保留原尾长，不把动画循环当音频循环。
  三类近战人声复用现有Audio模块、CueLibrary与每Actor的Voice频道，不另加动画事件播放。scripts/asset_extraction/apply_melee_voice.py --apply发布原研究计划并仅更新共享voice模块；显式调用 LinkMeleeCueSetup.BuildVoices，引用已导入340声库中的43条录音，维护16条绑定并复制三份来源计划到Effects/Link/Metadata/MeleeVoice。之后显式Bake并ValidateProfiles，Play/构建不自动重提取声库或重建绑定。
  当前39个技能键有38个人声事件（含移除旧jump_start误触发）；保留其它模块值及索引。普攻、跑攻、准备、释放、疲劳、跳攻按原typed BAEV PlayerFace→AS Voice→SLink映射，不把武器AtSound帧当人声帧。枪prepare只用已确认PV011_00，原PV011_0未解析；4/8/12连刺每次释放先播首次请求，原逐刺准入/优先级及随机历史未完整复现。实际触发/快照重放和PCM/频道验证见work/validation/melee_voice_20261109。
  本轮补齐所列主流程与三类蓄力体力消费，不声称融合、特殊倍率或原版实机逐帧一致性。原始消费证据与实际验证边界见工作区笔记/01 当前工程/近战武器拾取与装备.md、笔记/03 原版研究/近战武器拾取与动作.md。

玩家走跑动画
  Hotfix/Battle/View/Animation/PlayerAnimView.cs 是 Actor 到表现的绑定入口，读取 PlayerMoveComp.Velocity、PlayerComp 的走跑速度与 InputStateComp 的当前模拟方向。
  挂在 LinkPlayer.prefab 根对象，Animator 和模型朝向节点引用子物体 Link；CameraTarget 是独立节点。
  Hotfix/Battle/View/Animation/CharacterAnimSet.cs 是统一动画 SO，保存基础 Animator Controller、片段替换及动画参考速度、播放倍率、起停阈值和转弯表现参数。
  林克配置为 GameAsset/Characters/Link/Animations/LinkAnimationSet.asset，已经绑定到玩家预制体；旧 LocomotionAnimationSettings 已迁入此配置。
  Hotfix/Battle/View/Animation/PlayerAnimState.cs 保存每个角色独立的起停滞回与转向平滑状态，计算 Speed、PlaybackRate、Turn 与模型朝向。
  Hotfix/Battle/View/Animation/AnimatorPlayer.cs 为每个角色创建独立覆盖控制器作为基础 ControllerPlayable 输入，并创建手动 PlayableGraph；动作按配置直接创建片段/混合节点。
  SO 与基础 Controller 作为只读共享资源；播放图、进度、当前参数和覆盖控制器属于角色实例。PlayerAnimView 实现 IDisposable，表现集合在销毁实例前显式释放图与覆盖控制器、恢复原 Animator 控制器，OnDestroy 也复用同一清理入口。
  相同 Animator/配置重复 Init 时复用覆盖控制器并刷新片段，重置该角色的表现状态；不逐帧重建覆盖控制器；步态由 Controller 播放，技能动画显式定位到模拟相位。
  这些类型属于客户端 Hotfix/Battle，不装配成 Simulation 组件，也不进入服务器配置指纹。
  Editor/Animation/AnimationImportUtility 为 AdditionalCharacterAssets 处理常量曲线压缩与骨架路径匹配；只有显式执行资源导入时才更新动画资源。
  ActorViews 通过已有 ActorView.Init 流程绑定本地与远端玩家，动画表现位于 Hotfix/Battle/View。
  Init 直接缓存 Actor 已装配的组件，并立即采用快照恢复后的速度和朝向；远端玩家优先读取与位置同步的确认表现状态。Update 的执行顺序为 100，在 GameClient 后写入参数。
  IsMoving 根据实际水平速度并使用起停滞回判断；Speed 为实际 m/s；PlaybackRate 为速度除以走跑权重插值后的动画参考速度。
  Turn 由模拟采用方向 MoveX/MoveZ 与模型朝向的角差产生，正值左转、负值右转；不直接读取设备采样。
  模型朝向平滑跟随 TransformComp.Rotation 的完整三维旋转；玩家移动组件按实际水平速度更新旋转，停止后保留。快照绑定时立即对齐，静止时也继续完成三维旋转平滑。
  当前原始 WalkTurn 片段的上身倾斜很轻，明显压重心主要来自 RunTurn 片段；需要更夸张的慢走倾斜时在动画 SO 中替换对应片段。
  关闭 Root Motion；播放图由 PlayerAnimView 在 Update 手动求值一次，不再依赖 Animator 自动推进。表现不回写逻辑位置、速度或输入，不修改角色根节点与 CameraTarget 的旋转。
  继续使用 Link_Locomotion.controller；其 Walk 状态包含走跑与左右转向混合树。参数持续更新，不逐帧重播状态。
  Controller 只保留基础移动、跳跃、落地与持武器姿态的状态及混合树；动作片段与混合配方直接来自 SO，没有每技能状态或 SkillTime 参数。MovementCueView 从播放器的 ControllerPlayable 读取步态相位，动作覆盖期间抑制脚步提示。
  Controller 参数约定：IsMoving(bool)、Speed(float，m/s)、PlaybackRate(float)、Turn(float，左正右负)。
  现有 WalkRunBlend.asset 的 Speed 阈值为 1.575048 / 5.5555515 m/s，与 Player.json 默认走跑速度一致。
  调整逻辑走跑速度时应同步核对混合树阈值，使走跑权重与 PlaybackRate 参考速度插值一致；动画参考速度由动作本身决定。
  动画按画面时间播放，各客户端循环步态相位可不同；网络停帧时暂保留最后的移动表现，技能动作则按确定性 Tick 相位定位，不沿用自由播放的步态相位。

动画配置使用
  Project 右键 Create > Zelda > 角色动画配置，选择基础 Animator Controller 后生成基础片段槽位；配置动作 Clip/混合配方后再同步，槽位覆盖两者引用的全部片段。
  Editor/Animation/CharacterAnimSetEditor.cs 沿用 IMGUI 检查器：左侧原片段只读，右侧拖入要使用的 AnimationClip；留空时使用原片段。
  更新 Controller 或动作配置中的片段后点击“同步动画槽位”；仍存在的槽位保留已有替换，新增槽位默认使用原片段。
  同一原片段在 Controller 中多处引用时共用一个槽位；需要分别替换时，在 Controller 中使用不同的原片段资产。
  原片段按 Unity 对象引用匹配，不依赖字符串名称。配置验证拒绝空/重复/缺失/外来槽位、Legacy 片段和无效表现数值。
  复制动画 SO 可制作另一套角色动作，再赋给该角色 PlayerAnimView；替换片段需要与角色骨架兼容，循环设置在 AnimationClip 中维护。
  新增技能、受击或道具动作只需配置 Key、Clip、层与混合参数，并由逻辑输出 AnimationKey，不向 Controller 添加动作状态。移动变体使用平面 MotionRecipe 节点表，当前支持实际使用的一维线性混合。

本地玩家与摄像机
  Hotfix/Battle/View/PlayerView.cs 保存 CameraTarget 引用，在预制体 Inspector 中拖入摄像机环绕节点。
  ClientRoot.Views.LocalPlayerView 保存本地玩家的 View；所有 View 完成 Init 后由 ActorViews 发布 LocalPlayerViewChanged。输入使用 ClientProc.LocalActorChanged 提供的逻辑 Actor，不依赖 View。
  本地玩家移除时先发布 null，再销毁 View；远端玩家创建、移除不改变该属性，也不触发该事件。
  CameraRig 在 Inspector 中引用同场景的 GameClient；OnEnable 通过 gameClient.Root.Views 订阅事件，并立即读取当前 LocalPlayerView。
  因而相机先启用、玩家先创建，或相机重新启用，都使用同一条绑定流程。
  CameraProc 接收 PlayerView.CameraTarget，绑定 Cinemachine 的 Follow/LookAt；离开或相机停用时清空绑定，保留 yaw 作为 MovementForward 的参考；初始未绑定时默认朝向世界前方。
  场景保留一份 CameraRig 和 PlayerInputReader；玩家预制体不负责创建相机或采集鼠标视角输入。

手机操作面板
  GameAsset/UI/Mobile/MobileControls.prefab 保存左下摇杆、右下单剑攻击按钮、攻击键左上方的上跃按钮、攻击键上方的拾取按钮和生命/体力 HUD，sandBox001 沿用同一预制体实例。
  OutlineRing、AttackSolid、JumpSolid、PickupHand、DirectionArc 为圆框与实心图标素材；动作按钮内部透明，只显示浅色圆框和白色实心图标，无光晕。
  摇杆闲置显示144参考像素的空心小环，激活时用0.18秒过渡到216像素深灰圆盘，松手用0.26秒缩回并淡回小环。方向弧随推杆方向平滑转动，零幅度时隐藏，没有拖动手柄或中央白点。
  MobileJoystick 独占触点并调用 MobileJoystickFeedback；反馈的 DOTween 只改变图形的透明度、缩放和角度，240像素触摸范围、72像素输入半径和即时归零不受动画影响。
  摇杆闲置圆环透明度为0.27。TouchControlFeedback 将攻击图形从0.68、跳跃和拾取图形从0.55提亮到1，按下时轻微缩小，抬手恢复。动效使用非缩放时间。
  PickupHud 复用 World.Pickups.FindCandidate 的存活、接地、空闲、水平/垂直距离与共享静态盒遮挡规则，只提示最近的可拾取物品，同距按 ActorId。定位符可显示时，右侧手形按钮用0.16秒淡入。目标失效或定位符不可显示时立即停止接收触摸并用0.18秒淡出。按钮参考位置(-159,362)，触摸区域144×144。
  最近物品上方使用 PickupMarkerGraphic 绘制空心白菱形、短细引线与落点，不显示名称，不修改原模型或材质。定位符是SafeArea下的独立节点，参考尺寸36×68，位于物品根锚点的屏幕位置上方14；用0.15秒从0.9缩放至1并淡入，使用非缩放时间。切换目标时立即隐藏旧位置，再在新位置淡入。此前的模型描边、深色衬线和表面提亮已撤回，旧组件、材质与shader已移除。
  定位投影当前ActorView.transform.position，与共享拾取所用的物品根锚点对应，实际位于武器握柄附近；模型bounds只用于可见性和近裁面检查，不再用包围盒上沿中心决定标记落点，避免相邻弯刀、重剑之间的指向歧义。相机到模型上沿另做只读共享静态盒遮挡查询；离屏、近裁面、超出安全区、相机剔除目标层或静态盒遮挡时，同时隐藏定位符与触屏拾取键，不将提示吸附到屏边。该查询不包含人物遮挡，不能视为完整画面深度可见性判断。
  MobileControls 的拾取按钮按下时重新查询目标和提示可见性，再经 PlayerInputReader.RequestInteract 进入既有 InteractSequence。键盘E与共享结算规则不变；UI不直接删物品或换装备，逻辑Tick移动后重新选最近物品，未锁定画面提示的物品ID。拾取成功、目标被别人取得、换世界、停服或解绑会清理提示与定位符。
  场景中的 EventSystem 使用 InputSystemUIInputModule，绑定已有 InputSystem_Actions 的 UI 动作。
  MobileJoystick 替换旧 OnScreenStick 测试控件，固定圆形触摸范围内由一个 pointerId 独占拖动；松手回中，其他手指不能抢占。
  PlayerInputReader 直接读取摇杆的原始二维幅度，避免虚拟 Gamepad 的默认死区再次处理；InputProc 按镜头方向转换为定点世界输入。
  共享 PlayerMoveComp 保留模长，当前线性目标速度为“幅度 × RunSpeed”，超过单位长度时限幅；小幅推杆走路，大幅推杆跑步。
  线性映射及以 WalkSpeed 为走跑分界是本项目适配值，尚未证实为原版曲线。松手归零后仍按现有减速度停止。
  键盘仍为 WASD 走路、Shift 跑步、空格跳跃。大按钮沿用现有攻击入口；较小的箭头按钮按下立即请求跳跃，按住、抬手和其他手指不会重复触发。
  跳跃按钮使用 MobilePressButton 保留按压反馈与触点归属；MobileControls 绑定事件，经 PlayerInputReader 转交 InputProc.RequestJump，与键盘/手柄共用 JumpSequence，不新增协议或模拟状态。
  PlayerInputReader 只领取从 UI 外开始的镜头触点，滑动位移按屏幕高度换算到 1080 参考像素，沿用 CameraRig 灵敏度及俯仰限制。
  摇杆、按钮及视角使用不同触点；从控件开始的触摸拖出后也不接管镜头。触点结束、取消、失焦及切后台均释放。
  Hotfix/Battle/Input/MobileControls.cs 负责手机显示、安全区域适配，以及失焦/切后台时归零并释放按钮反馈。
  手机与启用“编辑器预览”的编辑器在本地玩家可操作时显示触屏控件。进入观战或结算后，操作区随 InputProc.BattleInputEnabled 收起。
  BattleRoyaleHUD 的补给、投掷位于右下，空槽放行镜头触摸。投掷按钮独占按住它的触点，滑动转向、松手投出。地图中的 BattleNavigation 与观战、结算面板共用返回房间流程。
  PlayerInputReader 屏蔽从 UI 开始的鼠标拖拽对镜头的影响，拖出摇杆区域也会持续屏蔽到松手。
  外观、偏移与大小在预制体中调整；MobileJoystick 的 Movement Radius 控制推满所需距离。
  正式贴图位于 GameAsset/UI/Mobile/Textures，PNG、.meta、预制体及输入代码一同纳入客户端版本管理。
  Unity 导入、运行和构建直接使用这些资源，不依赖本地美术源文件或生成/导出脚本；更新素材时替换同名 PNG 并保留 .meta。

战斗生命界面
  MobileControls 经 PlayerInputReader 绑定所属 ClientRoot；CombatHud 在画面 LateUpdate 读取回放结束后的生命状态，不向共享模拟写值。
  本人血条在有受控 Actor/CombatStateComp 时常显；对手血条跟随 ActorView 的显示位置，读取同一 ActorViewTimeline 的 Health、MaxHealth 与 LastDamageFrame，受击后显示3秒再淡出。
  扣血时主条快速变化、残影稍后追上；低于等于25%生命时静态显示暖色，与角色闪色共用 CombatStateComp 的定点低血量判断；远端时间线保留同一标记，零生命血条仍显示暖色。同一伤害帧不会因预测恢复而重复强调，回血与纠正同步恢复；完整快照、换世界和解绑清理旧界面。
  血条不接收射线，不影响屏幕滑动视角；桌面构建只隐藏触屏操作，仍保留生命 HUD。尚未接入出界判定、淘汰提示、战绩和设置。

本人操作体力界面
  MobileControls.prefab 的 SafeArea/CombatHud/LocalStamina 位于本人生命条下方，参考尺寸168×5、位置(64,-84)，复用已有 HealthTrack 素材；不新增本地美术工程依赖。
  CombatHud 在画面阶段读取本人的 CombatStateComp.Stamina、MaxStamina、IsStaminaExhausted，不修改共享模拟。StaminaBar 直接显示真实比例，不用延迟追赶的残影表示可用体力。
  初次绑定满体力时隐藏；消耗和恢复期间显示淡青色细条，回满停留0.7秒再以0.28秒淡出。显隐和颜色使用非缩放时间，数值在每次读取时立即更新。
  耗尽锁定由共享 IsStaminaExhausted 决定，部分恢复时仍为暖色，直到回满解除；空条通过暖色轨道保持可见。MaxStamina为0、死亡、解绑或换世界时隐藏，禁用清理动画。
  当前消耗来自共享配置：普通跑步/跑跳及三类近战蓄力已接入，普通走路、普通跳和普通攻击不扣体力；UI本身不发起消费，详见末尾体力配置与显示。

联机调试面板
  Hotfix/Battle/Networking/NetworkDebugPanel.cs 使用原生 OnGUI/GUILayout，挂在 GameClient 的同一个对象上。
  默认显示在左上角，F3 显示/隐藏；Inspector 可以调整位置和界面缩放，不需要 Canvas 或 UGUI。
  FPS、最慢画面帧、收帧/模拟/输入速率、应用流量和模拟耗时峰值统计最近 0.5 秒；文本每 0.5 秒刷新。
  逻辑目标频率固定为 64 Tick/s；收帧/模拟速率是本地观察到的实际帧数，不代表服务器 CPU 性能。
  帧号分别为最新收到的命令帧和本地已经完成的模拟帧，不能把最新收到帧当作服务器此刻的实时帧。
  待处理帧是 GameClient 命令队列长度；队列峰值、最长收帧间隔统计本次连接，重新启用 GameClient 时归零。
  收帧间隔以完整消息交付到 ClientProc.OnData 的时刻计算，包含网络传输和 Unity 轮询的影响；快照作为初始时间点。
  RTT 读取 kcp2k 已有的可靠 Ping/Pong 往返时间，不是完整的按键到画面响应时间；未采到值时显示“采样中”。
  应用流量只统计 GameClient 收发的协议字节，不含 UDP/IP/KCP 头、心跳、ACK 和重传流量；KCP 队列单位为分段数。
  客户端更新耗时计 ClientProc.Update 的收帧、权威协调、表现集合协调、输入采样与预测用时，不含渲染或晚阶段的 KCP 发送。
  帧校验显示 XXH3_128bits 一致/失步状态、校验帧/次数、双方完整 32 位十六进制哈希和失步帧数；初始快照校验也计一次。
  权威协调耗时峰值统计最近 0.5 秒内单个 Update 的接收确认、必要回放与快照恢复耗时；哈希包含在更新和协调耗时内。
  面板显示确认帧、未确认预测深度/9999 Tick 上限、回滚次数/最近深度、恢复快照请求次数。模拟速率包含重放步数。
  目标深度/抖动显示自适应目标及P99-P50到达抖动；到达余量为TargetFrame-ServerFrame，<=0表示迟到，旁边显示迟到/有效反馈累计数，和世界状态失步统计分开。
  首次失步记录到 Application.persistentDataPath/DesyncLogs，控制台包含日志路径和本地完整快照；记录后请求服务器最新帧末快照恢复；恢复快照本身仍校验失败则断开。
  校验统计断开后保留，下次连接初始化时重置。面板只读取统计，不修改固定步长、队列或世界状态。

命名与文件
  文件名与主要类型名一致；目录按职责划分，不把无关代码堆到 Core/Utils。
  共享运行基础使用 Zelda.Core；模拟类型按职责域使用 Zelda.Simulation.Math、Zelda.Simulation.Actors、Zelda.Simulation.Components 等命名空间。
  Actors 根的 ActorBase、GameActor、ActorMgr 使用 Zelda.Simulation.Actors；Components 的根目录与职责分组共用 Zelda.Simulation.Components。
  Configs 按 Common、Player、Physics 归组，ActorConfig 与 CompConfig 保留在根目录；类型仍共用 Zelda.Simulation.Configs。
  Prediction 与 Snapshots 分别使用 Zelda.Simulation.Prediction、Zelda.Simulation.Snapshots。
  Unity 自动生成的 .csproj/.slnx 不作为手工配置文件修改。
  移动 Unity 资源时同时保留 .meta/GUID，优先通过 AssetDatabase 或编辑器操作。

共享源码与仓库
  LockstepServer/shared/package.json 声明 com.zelda.shared；包根为 shared，Runtime 下的 HotUpdate.asmref 将同级 Core/、Game/、Simulation/ 与 Protocol/ 的源码归入客户端 HotUpdate 程序集。
  Unity 的包依赖为 file:../../LockstepServer/shared；服务器主项目直接编译自身仓库 shared/Runtime 下同一份源码，无需 Unity 工程。
  shared 包源码、package.json、.asmref 及全部 .meta/GUID 由 LockstepServer Git 管理；ZeldaUP Git 保存客户端代码、资源和 Packages/manifest.json、packages-lock.json。
  新机器将两仓库克隆为同一父目录下的 ZeldaUP、LockstepServer，检出配套版本后再打开 Unity；file 本地依赖不锁定服务器 Git 提交。
  共享源码只改 shared 一处并验证两端编译，不复制回 Assets 或 src；客户端设备采集仍位于 Hotfix/Battle/Input。
  JSON 只维护 LockstepServer/shared/Configs 一处，由服务器 Git 管理；Unity 通过同一个本地包读取。
  Actors、Worlds、Skills、SkillGraphs、HitDetectors、HitTracks、PhysicsShapes、AnchorTracks 各组内平铺 .json；GameClient 将八组及根目录 PhysicsLayers.json 一起加载并计算指纹，技能库和物理配置库在创建世界时注入。
  Hotfix/csc.rsp 为 HotUpdate 的 Unity Editor/Player 编译定义 ZELDA_CLIENT；.NET 服务器不定义此符号。
  共享代码中的客户端绘制声明使用 #if ZELDA_CLIENT，由各端编译器选择；裁剪保留清单仍位于本工程 Assets/Scripts/AOT/link.xml。
  服务器可独立 dotnet build/dotnet publish；客户端、服务器部署各自构建产物及运行所需资源、配置，不依赖开发机源码或本地包路径。

当前范围
  组件与技能模块均按类型声明的固定簇执行。技能模块按动作表现、状态控制、命中与效果、位移分簇，列表和时间轴使用同一顺序，只有簇内允许重排。界面行号与原配置模块索引分别映射，Hit 轨迹和快照继续使用原配置索引，加载配置不自动排序或写盘。
  时间轴使用紧凑轨道与 12px 逻辑字号；中文簇名、轨道名使用原生 Label 保留字体回退，标尺数字自绘时按面板像素比例处理。检测器编辑草稿只在对应窗口存活且 Key 匹配时覆盖预览，不序列化临时缓存。
  Tools/Zelda/Skill 配置：左侧搜索技能与连携图；技能工作区编辑总时长、添加/排序动画、命中、武器姿态与移动模块和拖动 Tick 窗口；连携工作区拖入技能创建节点，连接端口配置输入、窗口、条件和优先级。连携图以网格为背景，中键自由平移，滚轮围绕鼠标位置缩放；视图变换不修改节点位置，也不会标记配置未保存。节点可配置头尾，单节点可同时是头和尾；“整理链条”按头节点分行，可撤销，“框选全部”仅调整视角。每条转换有独立输出端口，拖动已有端口会重连。节点底部“完成”下拉框及右侧“完成后前往”可选择空闲或技能节点，也可拖动完成端口设置目标；指向技能时自动启动新的执行并显示完成连线，指向空闲时保留紧凑引用。跨链入口选中来源时显示完成连线，输入转换选中时显示对应连线；头尾和独立链归属规则同样约束完成路径。
  配置 Key 是文件名，已保存后保持稳定；“复制为新配置”创建另一个 Key。保存写入共享包 Skills/SkillGraphs/HitDetectors，完整库校验通过才落盘。当前文件在外部被修改时拒绝覆盖；窗口支持 Undo/Redo 与未保存切换提示。
  Skill 窗口底部校验提示保留完整内容高度，不参与主工作区的压缩；中央模块与时间轴、右侧属性各自滚动。
  Skill 库可按全部类型、角色通用、单手武器、双手武器、长枪和未分类筛选，并与中文名称/Key搜索取交集；计数显示当前与总技能/图数。类别从物品武器模块Kind→SkillGraphKey→节点SkillKey和角色直接受击技能引用推导，共享技能去重且可归属多个类别，不移动JSON目录。筛选只改列表，不切换当前文档或丢弃草稿；新建未引用配置归未分类。
  技能、图节点及图的DisplayName统一使用中文，内部Key保留；当前已实现的大师剑与普通单手武器共用one_handed的28个技能，通用动作显示“单手剑”，装备模型/刀光/音效仍分别配置。工具栏空间不足时换行，搜索与库标题不被纵向压缩。外部修改或删除文档后，干净窗口刷新到现有配置；未保存草稿保留，避免继续编辑已删除的旧图。
  连携图默认连线细淡，选节点突出其入边/出边，选转换突出对应一条；相关线后绘制，箭头随缩放适度缩小。前向曲线水平出入端口，回连/自连从源目标框外绕行，绘制和点击命中复用同一多段路径；不自动移动节点，也不做全图避障。
  技能 Hit 模块选择可复用检测器；检测器窗口编辑模型挂点、局部变换及 Box/Sphere/Capsule 形状。Skill 与检测器窗口通过 PreviewRenderUtility 内嵌预览模型和范围，可旋转、平移、缩放和框选，无需切换 SceneView 舞台。“烘焙判定轨迹”先保存当前文档，再将该角色可装备武器的全部连携图及角色独立受击技能按64 Tick采样到共享 HitTracks/*.json 与 AnchorTracks/*.json；角色不用初始图也能烘焙。武器图从共享 Item 的 Weapon 模块收集，不要求角色配置维护第二份清单。结果供两端确定性命中与受击查询使用，不生成刀光特效。进入 Play/构建前只检查来源签名，不自动重建；模型、动画、技能或检测器变化后需手动重烘。当前整份技能配置及武器图参与签名，只改音效等模块也会使签名过期。
  2026-11-10 Vfx 时间轴统一为完整播放范围：[StartTick,EndTick) 包含资源播放和消退，预览与 ActorCueView 均在 End 清除。60 段一次性粒子及16段刀光已迁移；刀光发射截止由完整范围扣除 TrailLifetime 推导，尾衰不在条带外继续。普通粒子按轨道年龄和固定实例 seed 求值，回滚重采样；命中火花与 Audio 独立事件不受此范围规则影响。SkillVfxWindow 在选择一次性粒子资源时采样实际粒子覆盖时间填充 End；手动结束点可裁短。正式 build_melee_cue_plan.py 与 ModulePatchPlan 的 vfxWindowSemanticsVersion=2 保持同步；历史配置重建脚本会恢复旧图，不用于当前工程重建。
  Skill预览按WeaponKind选择角色预览引用：单手沿用强化大师剑，双手/枪分别使用LinkTwoHandedSkillPreview、LinkSpearSkillPreview及对应A_Pose持有参考。类型从武器图的技能归属读取，不按Key前缀；配置GUID按工程记忆，缺失时恢复正式来源。PreviewOnly配置仅用于查看，Bake会转到同Actor唯一正式来源（原LinkSkillPreview保留全部武器挂载），避免覆盖完整命中/受击轨迹。当前Tools/Zelda仅保留Actor配置、Skill配置、弱网模拟，资源重建函数无常驻菜单。
  Audio时间轴统一为完整播放范围：End按实际clip长度/Pitch及装备、速度变体取最大范围，可跨出动作Duration，尺宽／预览时钟覆盖尾部并标注动作结束，角色保持末姿态。音频开始提示携带明确PlaybackWindowTicks与Loop，ActorCueView按显示游标处理起止；跨技能保留显式尾部，到End停止，独立命中／死亡／PlayLocal不受当前动作结束截断。音频状态不进快照，Cue窗口字段不是协议字段。scripts/asset_extraction/audio_windows.py消费Unity导出的output/Link/AudioWindowDurations.json；元数据及两份ModulePatchPlan已同步到Effects/Link/Metadata，缺失metadata不猜测一Tick。
  两个窗口显式选择 SkillPreviewProfile，包含 Actor 配置、模型 Prefab、CharacterAnimSet 和可选外部武器 Prefab/类型/持武器/收纳骨骼路径与初始姿态；外部武器只在隔离预览中生成，按动画绑定的武器类型显示，角色预制体无需预埋。通过 Assets/Create/Zelda/技能预览配置 创建，现有配置位于 Assets/Editor/SkillPreviewProfiles。预览不默认查找 Player.json、不读取 PlayerAnimView 私有字段，也不因存在 Hit 模块就猜测持武器状态；Weapon 模块覆盖配置中的初始姿态。通用模型无需玩家脚本。
  主 Skill 窗口按 64 Tick 播放、暂停、逐 Tick，或拖动主时间轴游标；未保存的检测器字段修改即时刷新预览。预览配置属于 Unity 编辑器资源，不进入共享 JSON/配置指纹；游标和选中的预览配置属于窗口状态。Move 预览复用 MoveModuleConfig.GetSpeed，沿初始朝向积分，不模拟地形或输入转向；运行时不读取 Unity 骨骼。
  节点位置仅存本机 EditorPrefs，不进入共享 JSON/指纹，布局不会随 Git 分享；只改布局保存不会重排 JSON。修改配置后须重新加载两端，运行中不会热替换 SkillLibrary。
  Actor 配置的 SkillComp 不配置初始连携图；Item 的 Weapon 模块配置武器图。CombatStateComp 配置生命、体力及 HitSkillKey/LaunchSkillKey/GetUpSkillKey，空手也通过 SkillComp.TryInterruptSkill 直接受击，击飞接地完成后交接起身；装卸武器图不取消角色独立受击。普通受击为48Tick的hit_light，进度及后续技能由SkillComp快照保存；生命、体力、伤害和击飞均由共享逻辑处理。
  模拟层已有 Math/Fix64.cs 定点数、Math/FixVector3.cs 三维向量和 Actors 分层类型。
  已接入玩家命令同步、组件状态快照，以及纯定点胶囊角色控制器与静态 Box 碰撞。
  物理使用方式、边界和预览入口见 Simulation/Physics/README.txt。
  SimulationWorld 持有 PhysicsCore，PhysicsCore 持有 PhysicsWorld。世界按稳定 ActorId 顺序将盒体和胶囊体转为 ColliderData(ActorId, Categories, Shape)，通过枚举函数提供数据；PhysicsWorld 筛选候选，PhysicsCore 统一重叠检测及移动求解，两者均不直接依赖世界、Actor 或组件类型。移动求解仍只处理盒体障碍。
  Edit > Project Settings > Zelda > Physics Layers 编辑32位交互层名称，保存至共享 PhysicsLayers.json。Actor 的 Box/Capsule“所属交互层”、控制器“阻挡交互层”和技能 Hit“检测目标层”均为原生掩码多选。名称与位编号来自配置，清空名称保留该位；没有角色特定分支。
  当前 Physic 为位0、AttackAble为位1；玩家移动胶囊属于 Physic，独立 HurtboxComp 属于 AttackAble。Hit 已执行重叠查询与受击技能打断。受击体始终是传感器，即使勾选 Physic 也不产生实体阻挡。
  Hit 的“受击类型”可选择普通受击或击飞；击飞时配置水平、向上初速度。Actor 的受击组件配置普通入口、击飞入口及是否面向来源。技能“结束后等待接地”在时间轴结束后保持最后逻辑采样姿态，实际接地后才进入配置的完成目标。
  CombatStateComp 统一生命、体力与受击：上限、恢复速率和等待由 CombatStateConfig 配置，Player 的实际值以共享 Actors/Player.json 为准；Hit 模块使用 DamageRaw 配置伤害。ApplyDamage、Heal、TrySpendStamina 供共享逻辑调用；当前值、恢复帧、LastDamageFrame 进入快照。IsDead 由生命值推导；死亡后共享层停止移动、跳跃和技能，退出玩法碰撞及受击查询，不自动移除 Actor；复活流程尚未配置，普通跑步、跑跳与三类武器蓄力通过 TrySpendStamina 消费体力。
  RagdollView 只在确认死亡后创建独立尸体；远端等待自己的显示时间线到达死亡。尸体预制体为 Assets/GameAsset/Characters/Link/Prefabs/LinkRagdoll.prefab，保留当前骨骼姿态和手持/背负挂点，暂停活体动画及布料。RagdollWorld 使用独立客户端 PhysicsScene，从共享静态盒体生成地面/墙体代理，按1/64秒求解11个身体刚体；骨骼运动不进入共享快照或玩法判定。尸体从开始显示计时，实际经过10秒后消失，不因逻辑 Actor 移除而提前销毁；结束世界统一清理。完整快照中的旧死亡不补播尸体。
  显式调用 LinkRagdollSetup.Apply 可从现有 LinkPlayer 重新生成尸体资源并绑定 RagdollView，同时将7组布料的绑定姿态预构建数据保存到 Assets/GameAsset/Characters/Link/Cloth/LinkRagdollCloth.asset，避免在死亡姿态重建拓扑时裁掉袖子代理顶点；修改角色或布娃娃资源后，仍需通过既有技能面板重新烘焙 Link 的命中/受击挂点轨迹。
  每次有效新增命中先独立结算伤害，再选择本Tick的受击反应；正在击飞而拒绝普通硬直时仍可受到伤害。同一Tick伤害可多次结算，闪色合并一次。
  ActorViews 为装配 CombatStateComp 的表现实例在运行时补齐 HitFlashView，不改预制体。闪色默认沿用原版 PlayerGameParam 的 RGBA(1,0.15,0.1,0.5)，A 表示初始混色强度，按24/30=0.8秒线性淡出，保留材质原透明度。通过 MaterialPropertyBlock 调整每个材质槽的 _BaseColor（或 _Color），红闪属于贴图乘色近似；原版使用专用 p_damage_color，尚未复刻其最终像素混合。
  闪色按有效伤害帧去重，远端读取画面所选时间线，本地还登记确认伤害以补足深回滚中漏过的受伤。完整快照屏蔽基准旧记录，但保留快照之后仍要重演的已显示伤害身份。闪色不重施硬直或击飞，不写回模拟。
  CombatStateComp.IsLowHealth 由0<Health<=MaxHealth×25%推导，不新增快照字段。低血量角色默认每2秒启动一次同色、0.8秒淡出的脉冲；远端按显示时间线血量判断，本地按最终模拟血量判断。受伤与低血量脉冲取较强值，回血超过阈值或生命归零即停止周期闪色，仍在进行的伤害闪色正常结束；禁用、完整快照恢复和销毁重置周期，等待完整快照期间不闪色。
  成功击飞后保护覆盖飞行、倒地及整个起身链，实际回到正常节点后再保护32Tick（0.5秒）；第一次击倒所在Tick仍先结算全部伤害，保护期间的后续命中不扣血、不打断、不重复击飞，历史形状补偿也不能绕过当前保护。InvulnerabilityEndFrame 随快照恢复，协议v24要求客户端和服务器配套更新。
  保护期优先显示白色脉冲，默认0.8秒一个周期、峰值强度100%，从底色平滑过渡到白色再恢复；周期与强度可在HitFlashView调整。本地读最终模拟状态，远端读所选显示时间线，不用画面时钟决定实际免伤。HitFlashView 初始化时按原材质复用本实例的运行时副本，固定启用发光，白闪随强度衰减基础色并增加白色发光，峰值覆盖为白色，保留透明裁切；结束/禁用恢复颜色，Dispose恢复原sharedMaterials并销毁副本，不修改共享材质资产。Assets/GameAsset/Effects/HitFlashVariants 中五份材质保留当前 Link 身体、剑与剑鞘的基础、法线和透明裁切发光组合，由 BattleContent 的 ActorPrefabs 分组收集。
  当前第四击使用击飞 → 起身 → 空闲链，复用确定性重力与角色控制器，没有布娃娃。大受击和起身分别使用 Nml_Damage_L_F（32 Tick）、Nml_Damage_L_F_Standup（96 Tick）；根运动关闭，位移只来自共享模拟。初始击退/向上速度为 5/8 米每秒，是本项目的可调近似值，不是已验证的原版常数。
  CharacterAnimSet 的技能绑定可配置进入混合时间，用于击飞到起身的姿态衔接；回滚定位直接恢复相位。远端动画沿确认快照播放，等待接地时保持与共享 AnchorTracks 相同的最后采样点，不读取客户端物理骨骼。
  Actor 配置添加“受击体”组件后，可编辑多个名称、形状引用、骨骼路径、位置/旋转跟随、类别和启用；“物理形状库”独立保存 Box/Sphere/Capsule 的局部变换与尺寸。Player 的 Body_Tgt 绑定 Spine_1，使用原版躯干胶囊的尺寸配置。
  Actor 预览优先使用关联 SkillPreviewProfile 的参考动画；Skill 配置勾选“受击范围”可随时间轴检查范围。统一“烘焙判定轨迹”同时生成 HitTracks 与 AnchorTracks；参考动画、角色、形状、动作变化后重新烘焙，进入 Play/构建前检查来源签名。上身技能以显式参考动画作固定底层，按配置 AvatarMask/权重采样；普通走跑仍只使用固定参考挂点姿态，不宣称与运行时混合动画逐帧一致。
  每次 Move 同步重读碰撞数据，不长期缓存碰撞场景；创建、移除、快照恢复和预览热更新在下一次 Move 生效，不新增编号或快照状态。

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
  归一化存在定点截断误差；PlayerMoveComp 保留输入幅度，仅对长度超过 1 的向量归一化限幅；Dot 判断反向，MoveTowards 按加速度逼近目标速度。

Proc 与 Actor 分层
  BaseProc -> ActorBase -> GameActor；ActorBase 实现 ISimulated。
  BaseProc -> SystemBaseProc；RootProc、GameProcess、SimulationWorld 与平台 Proc 继承 SystemBaseProc。ProcMgr 直接继承 BaseProc。
  运行归属保持 RootProc -> SimulationWorld -> ProcMgr -> Actor；GameProcess、平台 Proc 与 World 同为 Root 的直接子节点。
  BaseProc 提供 Id、Parent、Root、只读 Children 以及统一挂载、初始化和子树释放；SystemBaseProc 只提供 UpdateOrder。
  挂载先建立 Parent 与 Id，再执行 Init；初始化失败释放新子树并撤销挂载。查询只返回初始化完成的节点，已进入过生命周期的实例不能复用。
  通用能力接口 ISimulated、IFrameUpdate、ILateFrameUpdate 位于 Core/Interface，命名空间统一为 Zelda.Core；BaseProc 不提供默认空模拟或画面更新方法。
  ActorMgr 仍是根持有的普通创建服务；world.Procs 是 World.Init 挂载的必需 ProcMgr 子节点，管理器自身使用独立负编号。
  Actor 只保存在 ProcMgr.Children；Objects 按正编号枚举初始化完成的节点，不再另存对象表。
  SimulateAll(Fix64) 按帧开始时的 Actor 编号顺序调用 ISimulated；帧内新增从下一帧更新，已销毁对象跳过。
  内部 InitializeAndRegister(instance, id) 通过 BaseProc 挂载并初始化 Actor；Actor.World 从 Parent 对应的 ProcMgr.World 取得，不另存可写归属。
  业务创建和移除仍通过世界；AllocateId 供创建命令预留正编号，RestoreLastId 为内部入口，SimulateAll 与查询保持公开。
  TryGet(id, out instance) 查找 Actor 子节点，Count 返回子节点数量。
  各端必须在逻辑帧内以相同顺序创建对象；Unity 表现对象不参与分配。
  原 Actor.cs 已更名为 ActorBase.cs，类型统一使用 Zelda.Simulation.Actors 命名空间。

运行根与编号域
  RootProc 自身 Id=-1、Parent=null；Root.Add 先分配负编号并挂载系统，再初始化。Root.Systems 只枚举根的直接、初始化完成的 SystemBaseProc 子节点，包含 GameProcess、World 与平台 Proc，不包含根自身、嵌套 ProcMgr 或普通 ActorMgr。
  根统一分配 GameProcess、平台系统、World 与 ProcMgr 的负编号；世界 Actor 使用 world.Procs 分配的正编号。框架节点不占用 Actor 编号，也不进入世界快照或哈希。
  Root.TryGet 按负编号递归查框架节点，包含嵌套 ProcMgr；按正编号直接查当前 World.Procs。Root.Remove 的正编号分支仍经 World.RemoveActor，必需 ProcMgr 只随所属 World 销毁。
  ClientRoot 构造函数集中登记 InputProc、CameraProc、ClientProc 与 ActorViews，连接逻辑 Actor 输入绑定、相机方向与会话/表现通知；共享 RootProc 不依赖这些具体 Unity 类型。

通用状态机
  Core/StateMachine/StateMachine.cs 提供 Zelda.Core.StateMachine<TState>，GameProcess 与 SkillStateMachine 共同使用；它是普通协作者，不作为 Proc 树节点，也不注册状态对象。
  内核保存 CurrentState，通过可选 IEqualityComparer<TState> 比较状态；Transition(next, onExit, onEnter, reenter) 统一执行旧状态退出回调 -> 提交新状态 -> 新状态进入回调 -> StateChanged 通知。
  普通转换默认同态幂等；技能 EnterNode 显式 reenter=true，使同节点重新进入与 Reset 仍清空输入缓存并按需要重新启动技能。退出回调失败不提交新状态，进入回调或通知失败则保留已提交状态并向调用方抛出异常，不自动执行反向补偿。
  Restore(state) 静默恢复当前状态，不执行退出/进入回调或通知；技能快照原位恢复节点、输入和条件时使用它，快照字段与写入顺序保持原样，不重放技能 Start/End。
  普通 Transition 与 Restore 禁止在转换中重入；Terminate(finalState) 用于最终终止，可在状态通知期间嵌套调用，终止后拒绝普通转换和恢复并清理通知订阅。Game 根释放使用该路径，普通退出后返回 Ready 仍使用 Transition。
  游戏流程的合法跳转、技能图窗口/条件/输入缓存以及退出清理属于各自领域层；公共内核只执行转换顺序与通知，不依赖 Unity、技能图、世界或快照协议。
  SkillStateMachine 用 StateMachine<string> 与 StringComparer.Ordinal 保存节点；SkillComp 先完成目标构造，再把 EndSkill 与新技能 Start 回调交给同一次 Transition。输入窗口、单槽缓存、Bool 条件及技能快照继续留在共享 Simulation/Skills。

客户端业务流程
  Hotfix/Lobby/ClientStage 定义 Boot、HotUpdate、Login、Lobby、Room、BattleLoading、Battle、Settlement、Returning 九个阶段。首次启动依次进入 Boot -> HotUpdate -> Login。确认本场结束后进入 Settlement，离场经 Returning 返回 Room 或 Lobby。
  Hotfix/Lobby/ClientGameFlow 组合共享 Zelda.Core.StateMachine<ClientStage>。ClientSession 建立后依次调用 CompleteBoot、CompleteHotUpdate，将已完成的启动和更新推进到 Login。业务阶段独立于模拟根和世界快照，Dispose 终止当前流程并清除订阅。
  Boot.unity 是正式安装包入口。ClientBoot 持有启动阶段的 ClientContent，绘制首帧后初始化 BattleContent 并检查清单。有缺失资源时由启动页确认下载。准备失败时可点重试，详细错误记录在 Console。
  Android 客户端从 /updates/android/ 下载 BattleContent，先加载其中的 AOT 补充元数据，再加载 HotUpdate.dll.bytes。其他平台从 Resources 读取补充元数据，编辑器用本地 HotUpdate 程序集和 YooAsset 模拟包。ClientBoot 调用 ClientBootstrap.StartAsync。ClientSession 创建 ClientGameFlow、LobbyClient 和 ClientRooms，读取战斗配置并计算指纹，再通过 BattleContent 加载 Login.unity。成功后 ClientBoot 向 ClientSession 转交 ClientContent。
  发布代码更新时，切换到目标平台，执行 HybridCLR > CompileDll > ActiveBuildTarget_Release。从 Library/HybridCLR/HotUpdateDlls/<目标平台>/ 复制 HotUpdate.dll 到 Assets/GameAsset/HotUpdate/HotUpdate.dll.bytes。YooAsset > Bundle Collector 的 HotUpdate 分组会收集该文件，随后用 YooAsset > Bundle Builder 构建 BattleContent。
  构建 IL2CPP 安装包前，用 HybridCLR > Generate > All 生成目标平台所需文件，再用 Unity 的 Build Profiles 构建以 Boot 场景启动的 Player。Android 打包时自动保存裁剪后的 AOT DLL，资源构建工具从存档取出所需文件交给 YooAsset。发布细节见 ProjectSettings/ContentPackages/README.md。
  AOT/Content/HotUpdateView 接收可下载大小、已下载字节、总字节和每秒速率，提供检查、待下载、下载中、校验、失败与就绪六种显示状态。总量未知时仅显示已下载大小和可用的速率。
  LoginView 管理 Login.unity 内的登录和注册表单；未登录时，“注册账号”进入三字段注册页，“返回登录”保留账号并清空所有密码。注册先本地校验：账号为3–32位ASCII字母、数字或下划线；密码为8–128个UTF-16码元且不能全为空白，不Trim；确认密码按Ordinal比较一致，只在客户端使用，不发送给外围服。随后请求POST /auth/register，201后返回登录表单，回填服务器保存的账号名称并清空密码，不自动登录。
  登录POST /auth/login成功后保存会话并清空密码。常驻入口GET /auth/me确认会话有效，通过 BattleContent 异步加载Lobby，sceneLoaded绑定LobbyView，完成后提交Login -> Lobby。导航生命周期归入口，旧LoginView销毁时取消界面请求。加载失败可保留会话重试，登录页有会话时显示“进入大厅”和“退出登录”。LobbyView展示账号并提供退出，logout204或401后返回Login，其他请求失败保留重试。编辑器直接启动未绑定的Login或Lobby会返回Boot。
  LobbyRooms.cs复用LobbyClient的HTTPS、Bearer、取消与ProblemDetails，实现房间列表、创建、加入、本人房间、准备、开局、停止与本人入场信息。ClientRooms每两秒串行轮询；成员变更与读取串行，长时间start不占读取锁，因此可以显示starting及并发stop。修改请求超时只重新读取房间归属，不自动重放。进入大厅先查rooms/me恢复所属房；房内退出登录入口隐藏，先退出房间再注销，启动/战斗中不能新增成员，但个人可幂等离场；房主可结束整场，最后成员退出才回收实例。
  LobbyRoomListView与RoomView是Lobby场景的显示组件。LobbyView连接操作意图，ClientRooms拥有房间状态，ClientBootstrap协调阶段和导航。成员进入BattleLoading后获取本场入场凭据，校验协议版本和完整配置指纹，通过BattleContent加载BattleRoyale01，确认票据未过期后显式调用GameClient.ConnectFromRoom。场景与首快照完成后单次发送BattleLoaded，等服务器确认开战后进入业务Battle。凭据只在内存暂存，一次性票据开始连接后需要重新分配才能再入场。
  断线或手动返回由原GameClient/ClientProc/RootProcMono断开、清世界、释放单场根；常驻入口回Lobby场景并恢复房内，房间仍由服务器管理，返回不冒充stop或胜负结算。
  LobbyClient 使用UnityWebRequest与现有UniTask发送HTTPS，保留默认TLS校验，读取ProblemDetails与Retry-After，不自动重试。外围响应使用Newtonsoft JSON 3.2.2（UPM显式依赖）保留room:null语义；JsonUtility仅用于简单请求编码和错误文字读取。注册网络中断、5xx或异常成功响应提示结果未知。账号ID用long，密码与完整令牌不写日志；Session仅在常驻入口内存保存，正常切场保留，退出Play或入口销毁后清除，不写PlayerPrefs或磁盘。
  请求期间禁用表单和重复提交，解绑取消界面请求并移除所属回调。密码掩码和TouchControlFeedback保留。Login使用296字符静态字库，Lobby使用同一完整322字符source统一重烘焙静态字库，保留原GUID与材质/图集子资源ID；另有独立Noto Sans CJK SC动态后备字库与正式源字体，支持用户中文房名，不依赖工作目录或ArtSource。
  历史账号导航（2026-11-15）编译、25项隔离编辑检查及横竖屏预览通过；房间本轮证据见work/validation/room_flow_20261116，用户仍自行Play，隔离检查不能替代实际跨场输入体验。固定测试账号Test00001，统一密码仅存本机 /Users/my/.config/zelda/test-account.private.json（600权限），不进入源码、场景或Git。历史真实HTTPS账号及旧令牌检查见work/validation/lobby_navigation_20261115。
  2026-11-16房间验收：Unity编译0错误0警告，63项契约、33项UI、13项接线和10项真实协调器检查通过。经用户授权部署房间版/战斗DLL并补齐远端BattleServers，真实单人创建/start/本人票据/KCP/首快照/Link表现/权威帧/清理通过，71次哈希零失配；临时房间、实例和会话全部清理。公网外围由既有zelda-lobby.service托管。实际Play场景切换、多人与设备包仍未验证。
  先前账号表单接入的验证（早于大厅导航）：通过Unity编译；经用户授权从Login场景直接进入Play，最终34项真实按钮与HTTPS实库检查全部通过。覆盖本地校验、注册后回登录且不自动登录、大小写重复409、错误密码及密码首尾空格、Int64大ID、登录清密码、重复点击抑制、me/logout、注销后旧令牌服务端401、外部撤销后本机会话清理、解绑取消不回写、错误文案显示及无新增账号/取消异常。
  验证使用独立随机MySQL库、同一Linux发布包与现有可信证书，运行时临时绑定 https://47.122.106.128:80；正式默认地址仍为 https://47.122.106.128:5288，未改场景连接配置或正式进程/数据库。两轮临时服务、测试库及私密配置均已清理，80端口恢复空闲；Unity已恢复Login场景、Play stopped、场景未脏，原自动更新/后台运行/NotAllowed设置保持原样，Console为0 errors/0 warnings且编译正常，未手动清日志。设备包仍未验证。报告见相邻LobbyServer/tests/artifacts/unity-login-ui-result.json，接口说明见LobbyServer/docs/Unity账号接口联调.md。

游戏运行生命周期
  Game/GameProcess.cs 与 Game/GameState.cs 位于共享 Runtime/Game，命名空间为 Zelda.Game；GameProcess 是 Root.Game 对应的常驻 SystemBaseProc 子节点，早于平台模块挂载、晚于平台模块释放，不能由 Root.Remove 独立移除。
  GameState 只有 Initializing（初始化）、Ready（准备）、Loading（加载）、Playing（游戏中）、Exiting（退出）五个阶段；GameProcess 使用共享 StateMachine<GameState> 执行转换，只保留流程合法来源、世界就绪和退出清理规则，不建立状态对象或额外更新接口。
  共享根创建后的初态为 Initializing；ClientRoot/ServerRoot 在各自系统装配和事件连接完成后调用 CompleteInitialization 进入 Ready。
  BeginLoading 将 Ready 切到 Loading；客户端 GameClient 在读取配置和发起连接前进入加载，首份权威快照恢复、输入绑定与加入状态提交后由 ClientProc 调用 Game.EnterGame，进入 Playing。后续快照恢复和回滚不重走加载流程。
  服务端 StartServer 开始创建世界前进入 Loading，场景、命中历史、网络监听与 Root.Start 就绪后进入 Playing。
  ExitGame(Action cleanup) 组织本场退出：仅 Loading/Playing 的外层调用进入 Exiting，完成 cleanup 后回到 Ready；嵌套断线回调在 Exiting 中只执行清理，不能提前回到 Ready。Initializing/Ready 中调用仍执行 cleanup，状态保持不变。
  状态通知或清理异常不会跳过其余退出清理；退出完成后保留首个异常交给调用方处理。根 Dispose 先 BeginShutdown，状态保持 Exiting 直到释放，不再回到 Ready。
  State 为共享内核 CurrentState 的只读转发，StateChanged(previous, next) 转发内核通知，不再另存当前状态或重复实现转换、防重入和通知；普通转换同态幂等，根最终释放通过 Terminate(Exiting) 终止并清理订阅。
  Root.Start/Stop 继续只控制调度启停，不等同于进入/退出游戏；Game 不成为 CreateWorld、World.Step 或编辑器配置验证的前置条件。工具可直接 new RootProc 后创建世界，无需调用 CompleteInitialization 或 Start。
  Game 不接管 World、网络、Actor 或表现对象的归属和资源清理，不实现固定帧或画面更新；流程状态不进入世界快照、状态哈希或网络协议。当前只接已有初始化、配置加载、连接/监听、快照就绪与退出清理，不新增菜单或结算流程。

模拟入口
  共享 Core/RootProc.cs 提供可继承的纯共享运行根基，通过 BaseProc.Children 持有系统子节点，并持有 root.Actors 与可空的 root.World；Actor 子节点由 root.World.Procs 持有。
  new RootProc() 建立根身份、创建普通 ActorMgr，并挂载 root.Game 常驻流程节点；CreateWorld(configs, localPlayerId) 挂载 World，World.Init 再挂载必需 ProcMgr，形成完整父链；已有世界或正在清理世界时拒绝覆盖。
  客户端使用 ClientRoot，Input、Camera、Client、Views 是构造时完成装配的只读系统属性；服务端使用 ServerRoot，构造时完成 ServerProc 登记。世界仍在进入房间时创建。
  ClearWorld 先清空根的 World 引用，再通过 BaseProc 释放 World -> ProcMgr -> Actor 子树；根重置逻辑时钟，保留 IsRunning、NetworkDriven、ActorMgr 缓存与平台系统。重入清理直接返回。
  Dispose 进入 BaseProc 的一次性释放流程：先让 Game.BeginShutdown 进入终止退出，再 Stop、结束世界，让 ActorRemoved 发布时平台/表现模块仍存活，最后按登记逆序释放其余系统与 Game。释放先退出父集合，保留父链到子树、自身资源与移除通知全部处理完成，清理完再抛出首个异常。
  RootProc.FixedTickRate 固定为 64，实例 TickRate 保留只读访问，FixedDeltaTime = Fix64.FromRatio(1, TickRate)，即 1/64 秒。
  离线与联机使用相同步长；服务器不再接受 tickrate 参数，协议解码拒绝非 64 的快照。
  Start/Stop 控制开始与暂停；UpdateFrame(elapsed) 按 UpdateOrder、同级登记顺序调用实现 IFrameUpdate 的系统，再调用 UpdateTicks；LateUpdateFrame 使用本画面的同一系统快照，只调用 ILateFrameUpdate。
  帧内新增系统从下一画面开始更新，连晚阶段也不提前执行；移除系统立即跳过后续阶段。
  画面时间由外部 elapsed 提供，系统每画面更新一次；UpdateTicks 累计固定模拟时钟，单画面可执行零到多个 64 Tick/s 逻辑帧，Tick 事件提供帧号和固定步长。
  单次最多补算 8 帧，余量保留；Start 不重置帧号、对象或事件订阅。
  服务端 Program 持有 ServerRoot，通过 root.StartServer 启动监听、装载世界并开始运行；root.StopServer 停止运行和监听并清理世界。Unity 各适配器显式引用所属 RootProcMono。
  RootProcMono.Root 是直接创建的完整 ClientRoot；入口不再按需登记 Input、Camera、网络或表现系统。OnEnable 调用 Root.Start，成功后开始外部计时；Update/LateUpdate 转发到 Root.UpdateFrame/LateUpdateFrame，OnDisable 只 Stop，OnDestroy 才 Dispose。
  Started 通知失败时入口主动 Stop 并保留原始异常；订阅者在自身生命周期结束时释放订阅。
  外部使用 Stopwatch，不受 Unity timeScale 影响；长时间停顿也会保留待补算时间。
  NetworkDriven 模式下 UpdateTicks 不推进；ClientProc 向 GetPredictionSteps 传入本地经过时间，消费预算后预测并发送输入，再调用 ConfirmFrame 登记首次完成的帧。
  GetPredictionSteps 复用 RootProc 的计时余量，不提前改变 TickCount 或发布 Tick；历史重放不消费新的本地 Tick。
  TickCount 是当前首次完成的模拟进度，不代表权威确认；确认进度由 ClientPrediction.ConfirmedFrame 保存。
  历史回放不再次调用 ConfirmFrame，也不发布旧 Tick；服务器快照重建基准并重放剩余输入后才 ResetClock。
  SimulationWorld 写入帧输入后调用 world.Procs.SimulateAll(Fix64)；ActorBase.Simulate(Fix64) 按组件顺序分发 ISimulated。命中结算与帧号推进仍由 World.Step 组织，Root 不递归模拟整树；回放不重新采设备输入或更新相机、网络与表现模块。

事件系统
  RootProc.WorldChanged 在世界创建成功后通知新 World，清理子树后通知 null；ClientRoot 连接 ActorViews.BindWorld，ClientProc 不再单独发布世界归属通知。该事件只表达世界归属，不直接切换游戏流程状态。
  Events/EventBus.cs 是不依赖 Unity、Actor 或 RootProc 的通用纯 C# 事件总线，目前随共享 Simulation 程序集提供。
  每个 RootProc.Events 用于本场模拟生命周期通知；SimulationWorld.Events 用于所属 Actor 创建/移除通知。总线无独立全局单例。
  Subscribe<T>(Action<T>) 与 Publish<T>(T) 使用结构体事件；订阅返回 IDisposable，模块停用时释放自己的句柄。
  同一处理器可独立订阅多次；每个句柄只移除对应订阅，可重复释放。不自动补发过去的事件。
  单线程同步派发，按订阅顺序调用泛型委托，不反射派发或 DynamicInvoke。
  每次发布使用委托快照；发布期间增加/移除订阅从下一次发布（包括嵌套发布）生效，当前快照继续完整执行直到返回或异常。
  处理器异常直接向发布者传播并中止后续调用；总线不吞异常、不启动异步任务。
  Events/SimulationEvents.cs 定义 SimulationStarting / SimulationStarted / SimulationStopped，生命周期事件只由 RootProc 发布。
  Start：暂停状态发布 Starting；成功后设置 IsRunning=true，再发布 Started。已经运行时直接返回。
  Stop：先设置 IsRunning=false，再发布 Stopped；已经暂停时直接返回，保留世界数据、帧号、时间余量与订阅。
  Starting 失败保持暂停；Started 失败时已经进入运行状态，调用方需处理故障并 Stop；Stopped 失败仍保持暂停。
  生命周期处理器内禁止重入 Start/Stop；所有生命周期通知完成前 UpdateTicks 不推进逻辑帧。
  模拟状态的订阅与发布顺序须在两端保持一致，Unity 表现订阅不修改共享模拟状态。现有 Tick 与显式调度顺序保留。
  示例：using var subscription = root.Events.Subscribe<SimulationStopped>(_ => Console.WriteLine("模拟已暂停"));

逻辑组件
  Components/Interface/IActorComp.cs：声明 Init(ActorBase actor) 和 PostInit(ActorBase actor) 两个初始化阶段。
  Core/Interface/ISimulated.cs：Zelda.Core 命名空间下的独立模拟能力接口，声明 Simulate(Fix64 deltaTime)，ActorBase 与需要固定模拟的组件共同实现，不继承 IActorComp。
  Components/GameCompBase.cs：为 Init/PostInit 提供默认空实现，具体组件按需重写。
  通用、玩家和物理组件分别位于 Components/Common、Components/Player、Components/Physics；组件专用接口位于 Components/Interface，通用调度接口位于 Core/Interface；特性位于 Components/Attribute，基类、容器与 CompFactory 位于 Components 根目录。
  Components/Common/TransformComp.cs：继承 GameCompBase，保存 FixVector3 Position（默认零）和 FixQuaternion Rotation（默认 Identity）；两者均进入组件快照与哈希，Forward 由 Rotation 计算，不重复保存。
  Components/Common/MoveComp.cs：继承 GameCompBase 并实现 ISimulated，保存世界空间速度 Velocity，默认为零。
  MoveComp 使用无参构造；PostInit 直接缓存工厂已装配的 TransformComp。
  Simulate(deltaTime) 按“位置 += 速度 * 固定步长”移动；在逻辑帧中传入 root.FixedDeltaTime。
  SimulationWorld 每帧写入服务器确认输入，再由 ProcMgr 统一分发对象更新；不处理重力、碰撞或跳跃。
  PlayerComp 通过 ApplyConfig 读取 Player.Movement 配置，持有走跑速度与加减速度参数；MoveState 保存 Idle/Walk/Run 运行时状态。
  PlayerMoveComp 在 PostInit 缓存 PlayerComp、TransformComp 和 InputStateComp 的引用。
  每帧从输入黑板读取方向与 RunPressed，更新 PlayerComp.MoveState，再读取玩家组件的参数调整 Velocity 并更新 Position。
  松键减速时保留 Walk/Run，速度归零后变为 Idle；仅按跑步键而没有方向输入不会使静止玩家进入 Run。
  松键按 Braking 刹停，反向输入优先使用 ReversalAcceleration；移动组件不处理表现转向和动画；装配控制器时，坡度和台阶由控制器处理。
  控制器在 LastMove 保存 CharacterMoveResult；PlayerMoveComp 通过只读计算属性 HorizontalDisplacement 反馈水平速度，该属性从 X/Z 总位移中扣除解重叠修正并将 Y 置零。移动组件不自行拆分 Recovery，竖直速度规则、组件快照与协议格式保持不变。
  Components/Player/InputStateComp.cs：保存逻辑帧已采用的 PlayerMove，包括世界水平面移动、跑步、动作序号、攻击与投掷持有、三维投掷方向及命中补偿。快照持续保存输入状态，玩家身份在世界的控制关系中记录。
  黑板通过 SetMove 接收 PlayerMove，通过 Clear 清空。Unity 的 PlayerInputReader 从 Player/Interact 读取拾取按下，从 Player/Attack 解析非指针攻击键；鼠标攻击按指针是否从 UI 上按下决定，触屏攻击沿用独立按钮。
  Components/ActorCompSet.cs：Add 添加组件，Get<T>() 按具体类型查找，未找到返回 null。
  同一种具体类型只允许添加一次；Ordered 为只读集合视图，保留添加顺序并反映后续添加。
  ActorBase.Components 持有容器，GameActor 通过继承使用；组件实例仍可修改自身状态。
  组件装配完成后由 ProcMgr 初始化：先执行全部 Init，再执行全部 PostInit。
  两个阶段均按 Ordered 的添加顺序执行，当前没有拓扑排序；初始化中不增删组件。
  组件需要释放资源时实现 IDisposable；管理器销毁 Actor 时逆序 Dispose，再通知世界移除索引和 View。

Actor 输入采集
  Hotfix/Battle/Input/PlayerInputReader 取得项目 InputSystem_Actions 中的 Player/Move、Player/Sprint 与 Player/Jump；空格和手柄南侧键沿用 Jump 的已有绑定。
  读取器桥接设备采集，InputProc 负责相机相对方向转换和本地 jumpSequence；InputStateComp 只保存模拟已采用值，不保存设备状态或待发送输入。
  读取器把摄像机前向投影到 XZ 平面，并据此构造正交的前/右方向；W/S 沿镜头水平前后移动，A/D 沿镜头左右移动。
  组合输入通过 Fix64.FromFloat 转成 FixVector3 并保留幅度，CollectMoveInput 返回包含 PlayerId、世界水平输入、RunPressed 与 JumpSequence 的完整 PlayerMove。
  网络发送两个输入分量的 RawValue；共享模拟只对超过单位长度的输入限幅，斜向不加速。RunPressed 选择速度上限，摇杆使用跑步上限。
  服务器、客户端预测与回放都通过 SetMove 将采用的命令写入 InputStateComp；WriteSnapshot 仍依次写入两个方向 RawValue、RunPressed 与 JumpSequence，状态格式不变。
  本地采集数据用于生成逐帧输入；预测使用已固定的本地样本和远端上次模拟输入，权威确认后按同帧真实命令纠正。
  历史重放只读原量化命令，不重新采样相机/设备，也不重复发送；读取器的临时状态不进入世界快照与共享状态哈希。
  CameraRig 绑定本地 View 与视角参数；PlayerInputReader 桥接 InputAction、鼠标 UI 屏蔽和焦点变化。InputProc 持有玩家绑定、方向转换和跳跃计数。
  RootProcMono 在 Unity Update 中调用 Root.UpdateFrame：InputProc（UpdateOrder=-100）采集设备 → CameraProc（-50）更新视角 → ClientProc（0）处理网络和权威协调 → ActorViews（100）推进表现时间线。
  ClientRoot 在 Client.CollectInput 时调用 Input.CollectMoveInput(Camera.MovementForward)，并将 LocalActorChanged 接入 Input.BindPlayer；Reader/Rig 使用根中已装配的输入、相机和表现系统。Proc 在协调后每画面采样一次完整命令，供本画面新增的多个 Tick 复用。
  输入系统未绑定逻辑 Actor 或设备时返回 null；ClientProc 使用零方向、不跑步且沿用当前模拟 JumpSequence 的中性命令。停用、失焦或角色切换通过输入系统清理尚未发送的跳跃。
  PlayerAnimView（Unity Update 顺序 100）读取最终模拟状态；PositionView 的 LateUpdate 平滑位置，Root.LateUpdateFrame 统一调用网络晚阶段刷新 KCP 发送。
  InputProc 是根持有的系统，集中保存输入黑板、玩家绑定与待发跳跃计数；这些平台状态不进入模拟快照。
  PlayerInputReader 挂在场景的 CameraRig 对象上，每个客户端采集一份；玩家预制体不再挂它，远端角色不会写入本地相机输入。
  玩家由 ActorMgr 装配、ProcMgr 初始化；读取器只返回命令，不直接写入 Actor 的输入组件。
  输入采集不实现 ISimulated，不参与确定性逻辑帧的模拟。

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
  默认走路 1.575048、跑步 5.5555515 米/秒；加速 12、刹车 18、反向加速 22 米/秒²。早期调参记录见 output/Link/Movement/WalkTuning.json。
  Tools/Zelda/Actor 配置中选择 Player → 玩家即可编辑移动参数；编辑时克隆原值，只量化改动字段，校验通过后提交，保留其他参数及 Raw 精度。保存 JSON 后需同步两端并重新创建玩家。
  CompConfig.Prefab 使用 PrefabConfig，保存 PrefabKey 字符串；工厂将它写入 PrefabComp。
  PrefabComp 是通用组件，两端均可装配；它只保存资源标识，Unity 表现层负责查找预制体、实例化和绑定 ActorView。
  Player.json 已装配 PrefabComp，PrefabKey 指向 LinkPlayer.prefab；服务器仓库保留相同 JSON。
  配置列表保存组件的簇内顺序；ActorMgr 按 ClassName 调用创建委托，CompFactory 按类型声明的固定簇顺序稳定装配，同簇沿用配置顺序。
  客户端和服务器按同一组件列表装配；设备输入、摄像机和动画等客户端逻辑由 Hotfix/Battle 管理。
  组件标识作为 JSON 契约维护，改名时需同步现有配置与工厂映射。

Actor 配置面板
  Unity 菜单 Tools/Zelda/Actor 配置，界面由 Editor/Configs/ActorConfigWindow.cs 的 CreateGUI 创建。
  使用 UI Toolkit 原生编辑器控件，继承编辑器主题；同目录 ActorConfigWindow.uss 负责布局、间距与分栏尺寸。
  使用可拖动的三栏布局：左侧配置文件列表，中间组件列表，右侧选中组件的参数区；列表采用原生选中样式。
  左侧 Actor 库按角色、单手武器、双手武器、长枪、其他物品、场景物件和其他 Actor 折叠分簇；隐藏空簇并显示当前搜索结果数量。角色由玩家/角色控制器组件识别，场景物件由盒碰撞体识别，武器沿 ItemComp.ItemKey → 物品 Weapon 模块.Kind 分类，不按文件名前缀猜测。
  地面武器列表和顶栏复用物品的中文 DisplayName，缺省时回退 Actor 文件名；支持中文显示名和英文配置 Key 搜索，悬停保留原路径。分类只读展示元数据，缺失或损坏的定义回退显示，不改配置键、文件名、JSON 或联机指纹。
  组件按基础数据、输入与动作、技能执行、移动与物理、战斗交互分为固定顺序的折叠簇，仅显示当前Actor有组件的簇，增删与Undo/Redo后同步显隐，仅允许簇内拖动。Actor 簇与组件簇各自共用外层滚动区域，组件新增菜单同样按簇归类。
  右上角保存；更多菜单提供另存为、复制 JSON 和显示文件位置。类名与路径放在悬停提示中。
  默认保存目录 LockstepServer/shared/Configs/Actors；Player.json 是通过面板保存的玩家配置示例。
  顶栏“Actor 类型”选择已注册的 ClassName；Player 是配置文件名，GameActor 是实例类名。
  同类型不能重复添加，保存时检查组件依赖；编辑中的未保存修改在切换或关闭窗口时提示。
  参数、组件增删与拖拽排序支持 Undo/Redo；排序后选中项和参数区跟随该组件，保存时按当前顺序写入 JSON 的 Components 数组。
  每簇列表保存原配置槽位索引，原生拖拽后先记录 Undo，再只改写该簇槽位；撤销后同步刷新列表、参数与校验提示。预览辅助线按当前选中组件绘制：碰撞体显示自身，角色控制器显示绿色求解边界，受击体显示受击范围，其余组件只显示模型。
  选择带模型或碰撞体的有效配置时在右侧参数下方显示内嵌预览；顶栏“预览”可关闭或重新打开，预览分栏可拖动调整大小。
  ActorConfigPreview 与技能、检测器预览共用 ModelPreviewViewport，统一使用 PreviewRenderUtility 渲染及 CheckerGrid.mat 棋盘地面，不切换 Scene 视图或创建持久化预览资产。
  模型按 PrefabKey 读取预制体的可见网格和材质，以静态姿态显示，不运行预制体上的游戏脚本。
  碰撞体线框与模型叠加；选中盒碰撞体或胶囊组件后，可在预览内拖动手柄调整中心、尺寸、旋转、半径和高度。Alt+左键旋转视角，中键平移，滚轮缩放；其他组件预览可直接左键旋转。
  手柄与窗口字段修改同一份配置草稿，共用 Undo/Redo；通过窗口保存写入 JSON。纯逻辑或无效配置不打开空预览。
  配置切换复用预览资源；关闭预览、关闭窗口、进入 Play 或脚本重载时释放临时场景与蒙皮烘焙网格。
  选中 Player 的“移动”组件可编辑“速度（米/秒）”；保存后对新创建的 Actor 生效。
  添加“预制体”（G）组件后，右侧使用 Unity 对象选择框，可点击圆圈选择或从 Project 拖入预制体，选择 None 可清空。
  面板将资源 GUID 保存为 PrefabKey，重新打开时还原对象引用；保留 .meta 的移动、重命名不影响标识。
  旧的 Assets/... 路径仍可显示；新选择使用 GUID。服务器只保存字符串，不接触 Unity 对象。
  PrefabCatalogBuilder 在进入 Play 和构建前扫描共享包 Configs/Actors 下的 JSON，将 PrefabComp 的标识解析为预制体引用。
  自动生成 Assets/GameAsset/ActorPrefabs.asset；BattleContent 打包清单与依赖，开发战斗场景通过 GameClient 引用同一张表。
  Hotfix/Battle/View/PrefabCatalog.cs 用资源标识查找预制体；运行时不使用 AssetDatabase，服务器只保存相同标识。
  新组件实现 IActorComp（通常继承 GameCompBase），并在类上添加 [ActorComp("显示名称")]。
  Components/Attribute/ActorCompAttribute.cs 是两端共用的纯 C# 特性，声明显示名称、Description、Dependencies 与 Group。簇顺序由 ActorCompGroup 固定，类型归属由特性声明。
  依赖使用 Dependencies = new[] { typeof(TransformComp) } 声明，可声明多个依赖。
  面板用 TypeCache 自动发现带特性的具体组件，脚本重载时缓存一次；不再手工登记 Options。
  添加菜单先按簇再按类型名排序；加载不重写 JSON 列表，运行时固定按簇执行。特性不负责创建实例、绑定依赖或拓扑排序。
  右侧以 Inspector 字段行展示组件的公开/私有实例字段，以及有公开 getter 的非索引实例属性。
  隐藏编译器生成的属性后备字段，Position、Velocity、MoveX/MoveZ 以属性名称显示一次。
  当前窗口编辑配置模板，没有绑定运行中的 Actor；字段和属性只读展示类型及绑定提示，不调用 getter、不保存到 JSON。
  面板直接保存共享 JSON；服务器 build/publish 将其复制到输出 Configs。面板不提交 Git 或上传公网服务器。
  服务器使用 System.Text.Json 读取时设置 JsonSerializerOptions.IncludeFields=true。

Actor 管理与创建委托
  Actors/ActorMgr.cs 是根直接创建并通过 root.Actors 持有的普通类，跨世界保留；不继承 SystemBaseProc、不分配负编号，也不订阅逻辑 Tick。
  ActorMgr 保存 Dictionary<string, Func<ActorBase>> 和 CompFactory；每个类名对应一个创建委托，不保存存活 Actor 实例。
  默认 Register(nameof(GameActor), () => new GameActor())；多份配置可通过相同 ClassName 复用委托。
  类名使用 StringComparer.Ordinal 精确匹配；Register 直接 Add，创建时按配置 ClassName 取出委托执行。
  原版组织依据见 work/research/OriginalArchitecture/ClassOrganization/ClassOrganizationFindings.txt；C# 创建/初始化机制是本项目适配。
  内部 Create(config) 按 ClassName 取出并调用创建委托，装配后返回未初始化的 ActorBase；实际 GameActor 经 ActorBase 继承 BaseProc。
  ActorMgr 不依赖 SimulationWorld 或 ProcMgr，也不反查世界；SimulationWorld 调用创建服务，先设置 ConfigKey，再经 ProcMgr 挂载 Actor。
  内部 world.Procs.InitializeAndRegister 通过 BaseProc 在 Init/PostInit 前建立正编号与 Actor -> ProcMgr -> World 父链；Actor 只保存在 ProcMgr.Children，世界组织控制关系、快照及创建/移除事件。
  初始化失败撤销 Actor 挂载并清理资源，不发布 ActorCreated；已分配或为命令预留的正编号不回收。构造与初始化中不创建其他 Actor，各端须按相同顺序创建。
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
  装配前检查组件依赖；固定簇顺序保证动作决策、技能执行、移动求解的先后，同簇按配置顺序，全部装配后统一 Init/PostInit。
  Simulation 程序集由 ActorMgr 构造时登记；需要其他组件程序集时显式调用 RegisterAssembly，同一程序集可重复登记。
  AOT/link.xml 保留模拟组件的反射信息，避免构建裁剪移除仅通过配置引用的类型。
  注册和创建均在单线程使用，不在帧更新中动态扫描程序集。

调用示例与范围
    using var root = new RootProc();
    var world = root.CreateWorld(configs);
    long actorId = world.Procs.AllocateId();
    var actor = world.SpawnActors(new ActorSnapshot(actorId, "Actors/Player.json"))[0];
  服务器、本地玩家与远端玩家使用同一入口，按配置装配全部组件。
  configs 包含示例中的配置路径；SimulationWorld 按 ConfigKey 查配置，再调用 ActorMgr 的内部 Create(ActorConfig) 构造和装配。创建服务不负责读文件、生成 GameObject、发网络消息或推进逻辑帧。
  MoveComp.SetMoveDirection(unitDirection) 按 Speed 设置 Velocity；零向量停止，调用方负责归一化。
  网络创建命令和快照通过 SimulationWorld 调用创建服务，传入服务器确定的 actorId。

加入协议
  LockstepServer/shared/Runtime/Protocol 保存两端共用的消息类型与编码，不依赖 Unity 或 KCP；两端编译这份共享源码。
  KCP 连接成功后发送 JoinRequest(版本、配置哈希)，服务器校验后返回 JoinResponse(PlayerId) 和 WorldSnapshot。
  当前协议版本 41，包含持物投掷期间的走速上限。MoveInput 包含目标帧、操作输入、观察帧与发送时刻；InputArrivalFeedback 回传序号、目标帧、服务端收包帧及原发送时刻，供预测时钟调整。线格式详见共享协议 README。
  TransformComp 保存 Position 和三维 Rotation，帧命令/快照末尾保存 16 字节 StateHash；Comp 类型名用作配置与快照组件标识，并参与配置指纹与状态哈希。
  客户端、服务器程序及完整 Configs 目录必须一起升级；旧协议在握手时拒绝。
  快照保存所有世界 Actor 的配置标识和组件状态；玩家表仅保存控制关系。客户端先恢复完整世界，再上报输入并处理后续帧。
  JSON 源文件只放在 LockstepServer/shared/Configs；服务器 build/publish 将 JSON 完整复制到输出 Configs，先清除旧文件。
  Unity 通过 Packages/com.zelda.shared/Configs 访问唯一源目录。正式客户端将完整配置作为 BattleContent 的 SimulationConfigs 分组交付。
  ClientContent 以包裹中的资源相对路径还原配置键并计算指纹。独立测试场景由 GameClient 直接读取相邻 LockstepServer 共享包的 Configs JSON，以同样的相对路径生成键。
  各组内只允许平铺的小写 .json 扩展名文件，不支持子目录；根目录另允许 PhysicsLayers.json。ConfigBuildProcessor 在进入 Play 和构建前检查目录、层名配置、导出已有场景碰撞并更新 PrefabCatalog。
  每次连接前反序列化配置，并将全部原始 JSON 与相对键交给共享指纹算法。
  GameClient 将 Actor 配置只读字典与指纹传入 ClientProc.Connect；ClientProc 按服务器下发的 ConfigKey 创建世界对象，不加载资源或计算配置指纹。
  配置读取失败时 GameClient 停用自身，并通过 ClientProc 保留初始化失败状态与错误信息，调试面板仍可显示原因。
  服务器 ConfigFingerprint.Compute(目录) 读取磁盘 JSON；两端最终都调用 Compute(相对路径与内容集合)。
  算法统一按 Ordinal 排序路径并使用 /；对文件数量、路径和内容计算 SHA256，忽略 BOM、换行差异和 .meta。
  增删改名或修改任意 JSON 都会改变指纹；各类配置使用同一套规则。
  首包构建暂存 Unity 本地共享配置与战斗预制体目录，客户端按 BattleContent 清单读取配置。服务端返回的配置指纹要与客户端下载的完整配置一致。
  加入请求使用缓存的指纹；握手通过并恢复快照后才标记已加入、上报输入和模拟。
  指纹不一致时服务器拒绝加入，不分配玩家编号、不创建 Actor；TickRate 固定为 64，快照保留该字段用于协议检查，不包含在配置指纹中。
  ClientProc.PlayerId 在加入前和断开后为 0；IsJoined 表示加入结果与世界快照都已收到并恢复。
  PlayerId 是本次连接的玩家身份，不是登录账号、ConnectionId 或 Actor.Id。
  服务器在下一帧创建 Actor；老客户端执行创建命令，新客户端恢复该帧末的世界快照。

客户端连接生命周期
  GameClient 是 MonoBehaviour 桥接，Root 返回所属 ClientRoot，Proc 返回 Root.Client；网络、预测和统计保存在该常驻 ClientProc。OnEnable 调用 Connect(address, port, context) 传入场景连接配置与日志上下文；OnDisable 断开会话并清空 PlayerId，不移除根中的网络系统。
  初始化异常会停止连接，并在调试面板保留“初始化失败”和具体原因，避免一直显示“连接中”。
  运行中脚本重载后会重新连接并申请新的玩家编号；这不是恢复旧对局的断线重连。

通用 Actor 快照与玩家控制关系
  Commands/FrameCommands.cs：RemovedActors、SpawnedActors、JoinedPlayers 和全部受控玩家的输入；普通对象不要求玩家组件。
  Simulation/Snapshots/WorldSnapshot.cs、ActorSnapshot.cs：保存帧号、TickRate、LastProcId、全部世界 Actor，以及 PlayerId→ActorId 控制关系。
  ActorSnapshot 保存 ActorId、ConfigKey、组件类型名和状态字节；ConfigKey 是 Configs 下的相对路径，例如 Actors/Player.json。
  需要纳入快照的共享组件实现 ISnapshotComp.WriteSnapshot/ReadSnapshot；当前位置与完整三维旋转、普通/玩家移动速度、玩家移动状态和确认输入均已接入。
  静态配置、缓存引用、读取器的临时设备状态和 Unity 表现不序列化。新增需要保存和恢复状态的组件实现 ISnapshotComp 后即可纳入快照与哈希。
  shared/Runtime/Simulation/Snapshots 与协议、模拟层通过 shared/Runtime/HotUpdate.asmref 一起编进客户端 HotUpdate 程序集。
  WorldSnapshotSerializer.Write 按 ActorId 排序对象、按组件类型名 Ordinal 排序状态、按 PlayerId 排序控制关系；StateHash 不参与散列。
  WorldSnapshotHasher 使用 System.IO.Hashing.XxHash128，seed=0，返回两个 ulong 组成的 SnapshotHash。Unity 6.3 与服务器共用 shared/ThirdParty/xxHash 中的微软原版 System.IO.Hashing DLL，许可证、版本及 SHA256 在旁边。
  服务器 Step 后每帧算一次哈希；客户端用对应历史帧比较，预测命令不同先恢复其前一帧并重放，再比较权威同帧哈希。
  普通预测错误不计为失步；权威重放后哈希仍不同才记录报告并请求快照。初始加入/重同步恢复后捕获真实状态校验。
  GameClient 桥接公开 Proc 的统计，Hotfix/Battle/Networking/DesyncReport 输出首次失步报告，均不进入确定性模拟。
  World/SimulationWorld.cs：Actors 从本场 ProcMgr.Objects 按编号获取所属对象，不另存完整对象表；Players 只保存 PlayerId→ActorId。
  世界对象通过 SpawnActors 或帧命令的 SpawnedActors 创建；快照按 World 归属收集 Actor。
  SimulationWorld 在 Init/PostInit 前设置 ConfigKey，BaseProc 建立完整 Parent 链，Actor.World 通过 ProcMgr.World 取得；SpawnActors 先创建整批对象，再恢复状态，最后发布 ActorCreated。
  RemoveActor(id) 统一移除本世界 Actor，维护玩家控制关系并发布移除事件；不存在时返回 false，帧命令与快照恢复也复用此入口。
  World.Clear 只清理本世界 Actor、玩家关系、帧号和命中历史，保留 World、ProcMgr 与 LastId；root.ClearWorld 销毁完整世界子树，保留 ActorMgr 和平台 Proc。快照只保存 Actor 与正编号 LastProcId，Parent 链由创建过程重建；恢复不会重建 ProcMgr。
  Events/ActorEvents.cs 提供 ActorCreated(Actor) 和 ActorRemoved(ActorId)，表现对象按 ActorId 管理。
  每个 RootProc 最多拥有一个世界；不同根的对象表、编号和时钟互相独立。加入握手统一校验整个 Configs 目录中的 JSON 总指纹，通过后才允许加入。
  详细协议、运行方式和检查命令见 LockstepServer/shared/Runtime/Protocol/README.txt。

Unity 联机入口
  正式房间加载 BattleRoyale01.unity，使用 ClientBootstrap 获得的本场分配。直接打开开发战斗场景时，可用 GameClient 上的 Inspector 地址和端口调试。
  BattleNavigationView在加载和暖场期间可取消，立即通知leave并取消本地等待；Unity已提交的Scene加载完成后才回大厅，迟到且已取消的GameClient不会再连接KCP。主动离场/加载失败/断线均退出本人并重读归属，不自动重进旧Match，不实现断线重连。
  本轮Unity编译及24项隔离编辑检查、横竖屏状态文字/取消按钮预览通过；未进入Play、未访问真实HTTP/KCP或执行实际Scene导航。结果在work/validation/loading_lifecycle_20261116，活动Login、dirty=false、Play=false保持原状。
  当前 Player.json 的 PrefabComp 使用 Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab。
  GameClient 显式引用 RootProcMono，允许位于不同 GameObject；同一场模拟只由所属入口推进时间。
  正式房间流程在战斗场景加载后调用 GameClient 的房间连接入口。独立测试场景在 OnEnable 走 Inspector 直连。两种入口都先推进 Root.Game，再装配共享配置并调用 ClientProc 发起连接。
  Hotfix/Battle/View/ActorViews 是 ClientRoot 登记的常驻表现系统，通过 BindWorld 绑定当前世界；从 PrefabComp 取得 GUID，通过现有 PrefabCatalog 实例化 GameObject 并绑定 ActorView。初始化/重绑失败清理对应实例、记录 LastError 并抑制同实例重复创建；移除或换世界释放表现和订阅，不使联机会话断开。普通对象不要求 PlayerView。
  世界创建/清理由 RootProc.WorldChanged 通知，ClientRoot 将其连接到 ActorViews.BindWorld；ClientProc 发布 SnapshotRestoring、SimulationReconciled、StateConfirmed 和 LocalActorChanged，不持有 ActorViews 或 PlayerView。完整快照先重置表现历史，确认样本随后记录，恢复结束再协调 View；输入逻辑 Actor 的绑定在采样前独立完成。
  没有 PrefabComp 的逻辑 Actor 不创建 View；只有本地受控玩家提供 CameraTarget。
  更换外观在 Actor 配置面板中选择“预制体”；GameClient 不再单独指定 playerPrefab，避免两个入口不一致。
  sandBox001 的 GameClient 保留原有公网地址与端口作为手动模式配置，托管流程不使用它作为失败回退；服务器 config 参数选择新玩家的默认配置。
  运行公网测试前检出配套客户端与服务器版本，并同步整个 Configs JSON 目录及相对路径；本次未部署公网服务器。
  ClientProc.Update 接收网络、处理权威帧、采样输入并推进预测；Root 调用其 LateUpdate 刷新 KCP 发送。GameClient 本身不再承担画面 Update。每个新逻辑帧生成一条固定 TargetFrame 的输入。
  每个 Update 取出本轮待处理队列中的全部权威命令，复用列表统一登记后协调一次；保留收帧队列 64 条上限，不再按新增预测的 8 Tick 预算截断登记。本批命令造成的差异只重演一次，沿途使用全部已登记权威输入，连续权威帧仍分别校验哈希。随后最多新增 8 个预测 Tick；单次历史回放最多覆盖 9999 个未确认 Tick。
  常态新增预测由客户端本地 64 Tick/s 时钟推进；收包与 RTT 变化不直接决定这一轮要追到哪一帧。
  客户端与服务器的 KCP 发送窗均为 128 段，接收窗沿用默认 128 段；避免高延迟下启动预测填满默认 32 段发送窗，导致后续有效输入排队迟到。
  首次加入从最新收帧、RTT和2Tick安全余量预热；首个KCP RTT样本前使用实际加入往返耗时，无测量才退回100ms。普通快照保留自适应统计，权威越过预测头时向前重建基准。
  PredictionLeadController直接使用回传发送时刻，不保存逐条发送匹配缓存；迟到输入也采样，128份统计样本从反馈收到起保留2秒，以ServerFrame-发送时本地时钟帧+2归一化，防止调高后的旧反馈重复推高目标。近期P99决定所需偏移，P99-P50表示抖动，单次迟到尖峰也按其归一化需求立即调高。面板显示有效反馈样本数与距今时间，反馈过期时明确标记旧值。
  校准周期、调速幅度、追赶阈值及快增决策统一由该控制器的ResetClock/GetPredictionSteps负责；RootProc只累计/消费预算并登记已完成Tick。ClientProc传入100ns时间、世界帧进度和运行状态，执行输入采集、预测及网络上报，不另存一份校准状态。
  目标恶化时立即补齐100%缺口，本轮就给RootProc建立有界预算；稳定后每500ms消除当前偏移与近期P99所需偏移差值的50%，按整数向下取均值，要求调参后新发送的反馈，无新反馈不自行减小。常态时钟每秒最多校准一次且需要有效新样本，一Tick死区，误差按一秒64Tick换算为调度速率比例，最多加速5%或减速25%，大幅落后达到8Tick则向前重建预算。缩小实际超前距离时暂时少运行一些Tick，不倒退世界或改写已固定输入。
  每轮最多新增8Tick，始终P-C<=9999；触顶/等待恢复清积压，冻结期间不积欠账。反馈触发的快增也只消费可用窗口，不修改、重发旧输入，模拟步长始终1/64秒。
  权威队列最多 64 条，超过则合并为一个恢复请求；等待快照期间不累积旧帧，也不继续新增预测。
  本地窗口失焦时读取器返回中性命令，下一个新逻辑帧上报停止；已固定的历史输入不改写。远端未确认输入暂沿用上一模拟状态，权威到达后纠正。PositionView 平滑显示逻辑位置，相机跟随角色的 CameraTarget。

客户端预测与恢复
  shared/Runtime/Simulation/Prediction/ClientPrediction.cs（Zelda.Simulation.Prediction）是纯 C# 客户端协调器；两端编译同一份源码，服务端权威推进直接调用 World.Step，不运行客户端预测或服务端回滚。
  历史容量为 10000 槽，保存当前确认基点及未确认帧的快照、实际执行命令和本地输入；确认推进后释放旧基点引用。最大预测窗口为 9999 Tick（约156.23秒），即 PredictedFrame-ConfirmedFrame<=9999；常态目标仍由动态提前量决定。
  Receive 的批量入口先登记整批权威命令，再从最早差异之前的快照恢复，沿途使用已登记的权威命令并重新预测尚未确认部分；相同命令直接验证历史同帧哈希，缺帧不跳过连续确认。
  SnapshotRequest 只用于真正失步、历史不足或权威帧队列积压；服务器在帧末向请求者回复同帧完整快照。发送前检查 KCP 可靠消息上限，超限会话明确断开并安排清理已创建玩家，避免永久等待。
  快照 K 替换旧基准，K 之后已发送输入保留原身份并本地重放，不重新上报；服务器保留已接收的未来输入。
  SimulationWorld.RestoreSnapshot 对同 ActorId/ConfigKey 原位恢复，保留 Actor 实例与表现绑定；InputProc 的本地计数独立于世界状态，真实增删仍由 world.Procs 管理。
  恢复/重放期间模拟事件照常发布，ActorViews 暂缓表现增删，结束后 Reconcile 最终对象集合。
  服务端仍按TargetFrame消费输入，过期输入仍丢弃；动态提前量降低迟到概率，无法保证突发断网时所有输入都赶上。协议v24要求客户端与服务器程序配套更新。
  命中补偿最大8Tick（125ms）。ClientRoot 将 ActorViews 的最早有效远端确认播放整数帧接入 ClientProc.CollectViewFrame，每画面与输入一起采集并固定到新目标帧；没有观察参考时不给补偿，重演不重新采集。服务端只保存9槽判定形状历史，不保存完整世界历史；权威帧携带包含空结果的命中决策。客户端预测保持 Hits=null；权威全部 Targets 为空且其余命令相同时不因命中字段重演，仍校验完整同帧哈希；有目标时先按权威命中重演去重、伤害与受击，再校验哈希。输入/技能快照保存固定补偿偏移，远端技能动画继续读取同一共享快照格式。

编译与行为检查
  工作区根目录执行 dotnet build LockstepServer/LockstepServer.csproj --no-restore；Unity 改动检查 ZeldaUP 工程编译。
  按改动范围在当前场景检查输入、相机、动画、碰撞或联机行为，并恢复临时调整的编辑器状态。

DOTween 编辑器兼容
  DOTween 模块初始化、DOTweenAnimation 编辑器事件、预览管理器与 GUI 缓存的五个类型在 Unity 6.6+ 显式标注 NoAutoStaticsCleanup，保留插件现有初始化、订阅和清理流程，避免 Unity 静态生命周期分析重复报告 UAL0010/UAL0013。
  DOTween 1.3.045 在 Unity 7000.0.0a12/CoreCLR 下修正了 Editor/DOTweenEditor.dll 的两处旧 API：EditorUtils.IsValidBuildTargetGroup 中 ModuleManager 的反射程序集名由 UnityEditor.dll 改为 UnityEditor.CoreModule；GetAssemblyFilePath 改为 Path.GetFullPath(assembly.Location)，避免 CodeBase 返回 CoreLib 路径。分别解决自动 Setup 空引用和找不到插件/模块目录；其余编辑器逻辑和运行库保持原样。
  导入包中6份版本1的 DLL PluginImporter 元数据已通过 AssetDatabase.ForceReserializeAssets 升级并保留 GUID，避免 Unity 7 报低于最低支持版本。
  修补件使用新 MVID，供 Unity 重建回调 token 缓存；旧 DOTweenEditor.dll.mdb 与修补件不匹配，已移出 Assets，原 DLL、符号及验证工具备份在工作区 work/research/DOTweenImportAudit。
  升级或重新导入插件会覆盖该 DLL，届时检查新版是否已修复；不能只靠普通 C# 编译通过判断兼容，需验证编辑器 Setup 不再报错。

Link 衣袖表现
  MagicaCloth 异步网格构建可能跨越多帧；该构建链的临时原生缓冲区使用 Persistent 并由原有 using 及时释放，避免 TempJob 超过四帧寿命。同步编辑器入口仍保留各自原有分配方式；重新导入插件时需检查这些源码修补是否仍被保留。
  LinkPlayer.prefab 使用身体辅助骨修正、衣袖辅助骨修正和 MagicCloth 代理模拟；都属于 Unity 表现，不进入共享模拟、快照或网络协议。
  Animator 与位置 LateUpdate 完成后，ClothProxyDriver 在 MagicCloth.OnPreSimulation 恢复 17 根目标骨的绑定姿态，再调用 ClothPoseDriver 求值 8 个辅助姿态；模拟结束后按三角形绑定写回 8 根衣骨，避免上帧输出累积到下帧输入。
  BackCloth、ShoulderCloth、Sleeve、Sleeve_D 四组代理分别为 5/5/15/5 个粒子；拓扑、固定点、输入蒙皮权重和骨骼映射取自原版资源。Assets/GameAsset/Characters/Link/Cloth 下保存四个代理 Mesh；辅助曲线和绑定保存在预制体内，运行时不读取研究目录或 JSON。
  保留原衣服网格和权重，由隐藏的代理驱动衣骨；原来的肩布 BoneCloth 已移除。头发、马尾、裙摆沿用各自的 MagicCloth 组，不与肩袖重复控制骨骼；碰撞代理使用插件组件，不添加 Unity Collider 或 Rigidbody。
  目前辅助角分解、曲线合成及动态骨旋转采用经过动作检查的移植公式，MagicCloth 约束也与 Havok 不同；此实现不代表原版完整求解器。当前验证覆盖 Idle、跑步、转向、起跳与落地的抽样姿态，以及对象禁用、重新启用和位置朝向变化；没有验证安卓真机或所有动作。

物品配置与模型预览
  Tools/Zelda/Item 配置使用UI Toolkit编辑物品及其能力模块，只有物品库，没有独立武器定义页或Weapons配置库。武器模块直接维护类型、装备预制体、连携图和蓄力倍率；同类型模块最多一个，没有技能时间轴。预制体通过ObjectField选择，保存时自动转换为PrefabKey GUID，不暴露手填GUID输入。保存前检查全库引用、地面Actor的ItemKey及装备Prefab所需EquippedWeaponView；外部修改当前JSON时拒绝覆盖。新建、复制、搜索、Undo/Redo与未保存切换保护沿用现有编辑器约定。
  可拾取模块的“拾取音效 Key”配置成功提示，留空无声；现有六武器使用item.pickup。键盘E和触屏经同一InteractSequence结算，成功入包后等待权威确认，再由SkillCuePlayback→ActorCueView→CuePlayer播放；空按、失败或被他人先取不会播放，回滚重演不重复播。
  LinkCueLibrary的item.pickup绑定原SYS_ItemGet_Common，事件Volume=.15、Pitch=1、SpatialBlend=0、LocalOnly=true，仅本地受控角色播放完整一次；AudioChannel留空，连续拾取保留各自尾音，不替换人声/武器频道。新增CueBinding字段默认保留旧条目的公共3D行为。
  显式Zelda.Editor.Items.PickupAudioSetup.Build()从工作区output/PickupAudio/UnityImportPlan.json绑定已导入录音，不重新提取、导入WAV或改场景；仅更新该Cue条目，并输出GameAsset/Audio/Pickup/Metadata/PlaybackBinding.json。源录音与事件增益已核对，原版最终总线混音未还原；当前简化拾取没有Get动作，不无条件叠加Player.Get动作声音。
  模块卡片使用编辑器Inspector标题区域底色，与内部按钮/选择框的原生底色区分；边框使用原生默认边框，不给卡片增加按钮状态。预览直接按物品Weapon模块的PrefabKey自动加载装备模型；支持旋转、中键平移、滚轮缩放和框选。无武器模块时可指定窗口级预览模型覆盖，该选择不写入共享JSON。PreviewRenderUtility使用隔离场景，禁用预览对象的逻辑、物理、声音和粒子；切换/关闭/Play/重载释放临时模型和预览资源。未修改当前游戏场景。
  Item与Actor地面物品预览统一调用ModelPreviewViewport.SetGroundHeight，将棋盘移到各自可见包围盒最低点下方5毫米，保留模型、包围盒与碰撞/Handles原坐标。清空Item模型、Actor切回非物品时恢复默认地面；Frame只负责相机框选，Skill预览沿用默认地面。装备预制体的握持原点与收纳偏移不变。
  共享源为LockstepServer/shared/Configs/Items，武器参数内联Modules中的Weapon对象；进入Play/构建检查引用并更新PrefabCatalog，不自动保存面板草稿或重建动作资源。物品与模块配置变化会使判定轨迹来源签名过期，需显式烘焙判定轨迹；物品配置保存不热改已创建的世界，联机需重新加载两端配套配置。

体力配置与显示
  沿用MobileControls→CombatHud→StaminaBar本地细条，不新增第二套HUD。读取共享Stamina/MaxStamina/IsStaminaExhausted；初始满值隐藏，消耗和恢复显示，耗尽暖色直到回满，回满停留0.7秒后淡出。
  Player配置最大体力2000（原版两圈），恢复600点/秒；恢复等待22Tick，耗尽等待64Tick。普通跳免费且空中暂停恢复；跑跳在起跳时锁存资格，空中持续消费。未耗尽时余额不足费用允许动作并夹零；耗尽后跑步回退走路，回满才解锁。
  按用户规则，项目普通跑步就消耗体力；这与原版只对Dash扣费的资格不同。角色Player.Movement.RunStaminaPerSecondRaw与RunJumpStaminaPerSecondRaw分别配置跑步和跑跳费用（当前均300/秒），Actor面板可编辑。目标速度不超过WalkSpeed的低幅度摇杆免费；无输入、技能运动、击飞和死亡不扣普通跑步费用，顶墙没有额外免除。
  单手/枪就绪首Tick配置扣250，下一Tick起250/秒，满级保持继续扣；重剑就绪后300/秒、无250初费。各技能顶层配置持续费用、首次费用与阻止恢复，武器配置乘数；跨阶段首费不重复。空体力新起手进入原Sword/Spear/Lsword疲劳动作，中途扣空按已蓄档正常释放。两端协议34保存跑跳入口资格和蓄力初费已付标志，须重新加载配套程序/配置。
  显式MeleeWeaponActionSetup.Build()接入新增sword_charge_tired与spear_charge_tired原AS片段（141/96Tick），再由SkillHitTrackBaker.Bake更新HitTracks/AnchorTracks。进入Play/构建不自动重建。原版证据见工作区work/research/Stamina20261110，最终验证见work/validation/stamina_20261110。

材料投掷与道具表现
  F/右肩/触屏长按进入准备与持物瞄准，松手投出，X/手柄B取消准备或等待；失焦/缺失设备发取消序号，不误投快速点按后尚在准备的道具。ClientRoot把Camera.MovementForward和含俯仰AimForward分别用于移动和投掷。
  开始准备到物品实际离手的 Tick，水平移动速度最高为角色走速，无跑步体力消耗。物品离手后下一 Tick 恢复普通走跑判定。
  ActorViews 每个确认帧解析一次库存。补给音效和 HUD 读取最新确认库存，远端角色使用按播放游标推进的装备和道具动作。PlayerAnimView 每次更新从本地预测头或远端确认游标读取一次投掷状态，供手持物、item_throw_charge/item_throw_wait/item_throw 三段动作与瞄准俯仰共用。
  投掷由上身蒙版播放动作，基础 Controller 按相对瞄准朝向选择方向步态。BattleRoyaleEffects 本机飞行模型读预测，远端使用与投出者同游标的确认样本。烟、爆炸与遮挡由确认驱动。
  显式执行 BattleRoyaleAnimationSetup.Build 导入动作、保存角色 SO 和 Controller，按 64 Hz 离手 Tick 把手骨位置和俯仰支点烘焙到共享 Actors/Player.json，并更新技能轨迹来源签名。
  BattleRoyaleCueImporter.Build显式导入原烟5层、爆炸9层、预告4层及原mesh/纹理/HDR曲线，使用OriginalItem shader和本地InfiniteLife材质时钟。烟与爆炸的视觉比例不再乘玩法Radius，爆炸按最长层5.1秒回收。原十云分布/密度驱动与部分原生shader空间项仍有边界，不宣称像素一致。

  普通投掷物不再使用77Tick定时爆炸、预告声或红圈。共享首次有效阻挡设置实际ResolveFrame，确认该事实才播爆炸，未碰撞超时只移除。MaxFlightTicks1024是清理时限而非原引信。资源中的原warning四层保留，不在普通飞行调用；原燃烧/附件等触发尚未接完整化学系统。
