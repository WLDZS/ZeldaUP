波克布林移动配置（2026-10-23 两轮原始工件静态核实后）

资产：BokoblinMovementTuning.asset
类型：Zelda.Characters.BokoblinMovementTuning
脚本：Assets/Scripts/Runtime/Settings/BokoblinMovementTuning.cs
同一 SO 保存具体配置；原始元数据和反编译证据放在 Unity 工程外。

这次新增/核实
  行走、跑步的速度逼近比例均0.1，转向响应比例均0.14。
  到达距离：行走0.5、跑步0.2。
  世界初始化重力模长29 m/s²，角色GravityScale默认1；普通Jump图使用50 m/s²。
  原CCT最大坡角默认75度，已确认角度转弧度和cos计算。
  原CCT初始沿重力速度上限200 m/s；动作可覆盖，不是全状态恒定终端速度。
  新增8个地面配置原值，来源及行为边界见下文。
  普通无武器Walk/Run局部播放倍率默认1，淡入5个归一动画帧。
  movementFadeFrames是淡入配置；MovementBlendSeconds由5/30推导，约0.166667秒。

速度数据流
  行动图选择目标 -> Walk/Run模块 -> 公共移动函数 -> 控制器 -> 碰撞后结果。
  父行动图向SpeedMps传WalkSpeed=3 m/s或RunSpeed≈8.4 m/s；模块默认3不是最终输入。
  公共移动函数将标量速度原样传入CCT；积分器乘方向后加入物理速度，没有除以30。
  m/s来自原SpeedMps契约和秒制积分链，未做原游戏场景绝对米标尺的运行时校准。
  其他原配置：逃跑9、侧移3、后退-3、举物行走1.5。
  行走/跑步目标转速分别为240°/s和180°/s；其他转向原值为逃跑600、后退450、通用900。
  Walk/Run的原角度包装器、AI resolver、黑板F32绑定和Common参数链已闭环，
  转换后的rad/s进入转向函数；响应平滑仍生效，不表示立即按完整目标角速度转动。

两个比例的区别
  速度逼近：v += (target-v) * (1-pow(1-response, dtFrames))。
  减速保留：v *= pow(retention, dtFrames)，角速度同理。
  dtFrames使用30Hz归一帧；有时间倍率，不能把比例固定乘在每次Update上。
  response=0.1是接近目标速度差的10%；retention=0.1是只保留当前速度的10%。
  线速度保留：普通0.1/强0.05/弱0.7；角速度：普通0.45/强0.2/弱0.7。
  原减速行动Strength: 0不衰减、1强、2普通、3弱。
  普通攻击图减速节点选择弱；Wait还有直接设速度0的分支，不能一律同样刹车。
  转向先平滑角速度，再按角差和允许转角限制朝向；不只是固定RotateTowards。

物理时间与状态覆盖
  rawFrames = inputTicks * 0.5
  globalScale = clockScale * commonTimeMultiplier
  dtSeconds = min((1/30) * rawFrames * globalScale, 0.999)
  物理context+24的秒数进入movementInput+44，再用于velocity += acceleration*dtSeconds。
  暂停/调度条件可跳过更新，输入未变时保留原值；公式不是无条件墙钟推进。
  movementInput+48是rawFrames，+4C是globalScale；各消费者使用的时间域应分别确认。
  普通Jump进入时保存effectiveGravity，更新时将其方向乘50传给SetGravity，退出时回传保存值。
  getter读有效重力，setter写baseGravity后再乘GravityScale；默认scale=1时恢复原有效向量，
  非1倍率下不能直接套用相同恢复结论。该结果不代表所有JumpAttack。
  200限制沿重力的速度分量，保留垂直分量；动态倍率、模式及原生setter可改变实际结果。

地面配置与边界
  ThresholdStepHeightOffsetAsWall=1：Bokoblin覆盖EnemyBase的0.2。
  BounceSuppressor.ThresholdVelY=20：EnemyBase显式覆盖，原生工厂默认10。
  GroundEdgeUnstucker.ApplySpeedY=-5、ApplySpeedXZ=0.5、RayCheckLength=2、
  RayCheckYStartOffset=1、RayCheckYThresholdLength≈0.1、DeltaFrame=2。
  后六项来自原生工厂默认及继承回退；资源只指定UnstuckerType="Defaul"（原拼写）。
  BounceSuppressor的Y阈值为20*rawFrames；已见正Y乘0.55、下坡负Y乘1.5等条件路径，
  不能概括成每帧设置固定向下速度。
  边缘修正使用selectedDirection*ApplySpeedXZ + (0,factor*ApplySpeedY,0)。
  factor缺省0.5，特殊路径0.25，还可取已有计算值；其全部来源和触发条件未重建。
  射线起点为P+localUp*RayCheckYStartOffset，终点为P-localUp*RayCheckLength；
  命中后的高度差比较使用RayCheckYThresholdLength。DeltaFrame=2进入计时器重置值，
  完整计时器语义未独立核实，不能解释为“每2帧必触发”。
  台阶墙阈值的读取及状态+2DC写入已核实；候选消费者经另一嵌套owner路径，
  对象身份尚未闭环，不能从值1推导可跨越1米台阶，也不等于Unity stepOffset。

动画状态覆盖
  局部播放倍率1只描述普通Walk/Run缺省。冻结、睡眠中断和死亡相关图有ASRate=0分支。
  Enter保存旧倍率，激活期间重施请求值；Leave只有IsUndoOnLeave=true才恢复保存值。
  不同死亡分支的恢复标志不同，不能统一说退出后恢复1；节点存在不代表全部路径必经。

旧调试字段
  acceleration=12、braking=18、reversalAcceleration=22等旧字段已隐藏，
  序列化数据保留兼容，不作为原版提取结果。旧gravity=24、terminalFallSpeed=40、
  slopeLimit=45亦隐藏，使用上面的原版命名字段区分引擎语义。
  groundStickSpeed=2和stepHeight=0.28没有已验证的原版对应项，不能假称已核实。

使用范围
  当前Bokoblin.prefab只有模型/动作预览，没有移动驱动，修改SO不会自动移动它。
  最大坡角75是原控制器配置，不保证Unity slopeLimit具有相同坡面行为。
  世界重力29、上限200是初始化参数；世界/角色倍率及状态覆盖仍会影响结果。
  动画播放还受角色/动画上下文倍率与暂停影响；原淡入曲线也不等同线性CrossFade。
  导出动画采样60Hz与原生30Hz归一时间单位不同；本次未修改FBX、Animator或场景。
  本次是原始配置及机器码静态核实，没有原游戏运行轨迹，不承诺Unity行为已等同原版。
  调查覆盖163份关联AINB文件：138份含节点图合计3316个节点，25份模块无序列化节点。
  已查节点未发现沿重力上限setter，不排除无节点模块及其他原生运行时调用覆盖它。

资产验证
  Unity保存和独立核验已完成：39个Inspector可见配置字段，原17个MovementParam值的
  float32表示不变，9个隐藏旧字段保留且不变，资产GUID及场景不变。
  Unity isCompiling=false，编译诊断为空；状态覆盖证据已独立复核。

研究记录（路径相对于工作区，即ZeldaUP的上一级）
  output/Bokoblin/Movement/NativeMovementVerification.txt：公式、调用链、证据和未决边界。
  output/Bokoblin/Movement/NativeMovementVerification.json：Evidence ID索引与字段核对。
  work/research/BokoblinMovement/NativeMotion/：本类继承、父图和时基证据。
  work/research/BokoblinMovement/NativePhysics/ControllerPhysicsVerification.json
  work/research/BokoblinMovement/NativePhysicsTime/：秒制物理步长与速度单位闭环。
  work/research/BokoblinMovement/NativeAngleBinding/：转速原角度到rad/s的绑定闭环。
  work/research/BokoblinMovement/NativeGroundStep/：8个地面配置与未决行为边界。
  work/research/BokoblinMovement/StateOverrides/：普通Jump、ASRate=0及覆盖范围。
  work/research/BokoblinMovement/NativeTimeContext/：AI/动画时间上下文传递。
  work/research/BokoblinMovement/NativeValidation/：原字节fixture、manifest及REA结果。
  work/research/BokoblinMovement/BeforeNativeVerification/：修改前脚本与资产备份。
