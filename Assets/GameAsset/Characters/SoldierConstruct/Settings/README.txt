兵队魔像Ⅰ移动与动作配置

SoldierConstructMovementTuning.asset 保存 Enemy_Zonau_Robot_Junior 的具体研究配置：
56 个数值或布尔字段，以及 16 个已导出的 AnimationClip 引用。
对应类型位于 Assets/Scripts/Runtime/Settings/SoldierConstructMovementTuning.cs。

使用
  在 Project 窗口选中 SoldierConstructMovementTuning.asset，即可查看和修改参数。
  每项 Inspector 提示说明原字段、适用分支及当前证据范围；试调前可复制一份资产。
  动作引用位于“已导出的 Unity 动作引用”下，全部引用本角色现有独立 .anim。
  当前 SO 用于参数研究和后续驱动取值，没有接入 AI、移动或 Animator 控制逻辑。
  修改参数不会自动让预览 Prefab 改变速度、转向或动画过渡。
  SoldierConstruct_URP.unitypackage 包含本 SO、对应脚本类型和角色素材。

目标速度、响应与转向
  行走 3 m/s，跑步 8.4 m/s。逃跑配置 9、侧移 3.5、后退 -3、举物行走 1.5。
  后退速度保留原符号；若后续驱动已经使用后退方向，应避免再次反向。
  行走/跑步转向速度分别为 240/180 度每秒；原生通过角度包装转换为弧度使用。
  逃跑/后退/原地转向原配置分别为 600/450/900，不能据此认定其他行动使用完全相同的算法。
  行走和跑步的速度逼近比例均为 0.1，转向响应比例均为 0.14。
  原地转向和快速转向另有 0.16、0.7 的响应配置。
  行走、跑步的到达距离都是 1。这是兵队魔像父图覆盖的值，
  不是共享模块内部的默认 0.5/0.2，也不是刹车加速度。

  速度逼近采用：
    alpha = 1 - pow(1 - r, dF)
    vNext = v + (target - v) * alpha
  其中 dF = 30 * 当前线程选中时钟的缩放秒数；转向还存在角速度响应和角差限幅。
  因此没有把它伪装成固定的 acceleration 或 SmoothDamp 时间。
  后续实现若每个 Unity Update 都固定 Lerp 0.1，会引入帧率依赖。

侧移有自己的响应限制
  StrafeSpeed=3.5。原图将当前CCT前向速度接入QueryApproachSpeedMinMax，
  它使用ApproachRate=0.12、MinRate=0.01、MaxRate=0.1。
  常规有限输入、有效比例及非负时间步下：
    candidate = (target - current) * (1 - pow(1 - 0.12, dF))
    minStep = abs(target * 0.01) * dF
    maxStep = abs(target * 0.1) * dF
  保持candidate方向，把变化幅度限制在minStep/maxStep之间；
  剩余差值不足最小步时直接到达target，零变化不推进。
  目标3.5、dF=1时，步长范围0.035至0.35；从0开始的第一步为0.35。
  dF来自所选缩放时钟的30Hz归一帧量；这三个值不是Unity固定加速度。
  InitSpeed参与查询状态初始化，不能把这个过程无条件等同于每次Update重置。
  目标速度为0会使步长上下限都为0，不能用这个查询作为通用制动器。

减速配置
  线速度保留比例：普通 0.7、强 0.05、弱 0.7。
  角速度保留比例：普通 0.45、强 0.2、弱 0.7。
  相应减速行动使用 vNext = v * pow(r, dF)，这里 dF 来自角色 AIcontext，
  不能无条件等同于速度逼近所用时钟。0.7 表示每归一帧保留 70%，
  和上面的“向目标逼近 0.1”是不同含义；实际选用哪一档取决于行动。
  兵队魔像普通线速度保留比例为 0.7，不是波克布林的 0.1。

物理初始化与地面处理
  世界初始化重力模长 29 m/s²，角色重力倍率 1，初始沿重力方向速度上限 200 m/s。
  最大坡角 75 度，EnableMaxSlopeAngleContact=true。
  这些值分别来自世界/CCT 初始化和本角色配置；状态可以重设重力或速度上限，
  原生碰撞、坡面算法也不能直接等同于 Unity CharacterController。
  台阶墙判定阈值 1 的配置继承和写入已确认，真正下游消费者仍待追踪。
  新证据排除了旧候选的直接关联：候选读取来自另一个独立分配对象，
  该对象同偏移初值为1.5；不能凭两个对象都使用+0x2dc偏移认作同一参数。
  后续是否有跨对象复制仍未知，不能由此断言参数无用。
  不能把它理解成可跨越 1 米台阶，也不能直接赋给 Unity stepOffset。
  弹跳抑制 Y 阈值 20 还乘未缩放的 30 Hz 归一帧步长；Jump/FreeMove 模式禁用。
  边缘脱困配置为 Y 修正 -5、方向修正 0.5；条件合格时加到工作向量。
  普通模式Y增量为-5*0.5=-2.5；特殊模式的合格分支为-5*0.25=-1.25。
  方向项先清Y再归一化，不会另外贡献Y。特殊模式的启用者仍未全部追明，
  不能把特殊分支当魔像的常态。水平项另有角度门禁，不保证每次都会产生。
  处理受模式、接触、射线及计时条件控制，不是恒定贴地速度。
  射线起点向上偏移 1、终点向下偏移 2，默认两点间距 3；高度差阈值 0.1。
  DeltaFrame=2已确认是条件持续合格后的等待量。剩余量大于float epsilon时，
  按所选缩放时钟的30Hz归一帧量递减，并立即返回；下一次合格调用才会修正。
  以每次dF=1为例，第1、2次只递减，第3次开始修正；dF=0.5则第5次开始。
  超时后不周期重置，后续每次合格更新继续修正；某些门禁失败才重新装填等待量。
  这是局部算法示例，不是原游戏实际调用频率或轨迹测量。

普通跳跃与跳跃攻击
  普通 Jump：重力模长 50、JumpHeight=1、MaxSpeed=21。
  该行动将当前重力方向乘 50 交给基础重力 setter，再乘角色重力倍率；
  在默认倍率 1 下，离场恢复入场重力。
  JumpAttack：高度配置 1、前向速度上限 21，但读取当前有效 CCT 重力。
  不应给它直接套用普通 JumpGravity=50；已连接输入也不使用 -9.8 的未连接回退值。
  水平求解已闭合。令h为高度，g为当前重力Y分量的相反数，dy为目标与自身的高度差：
    T = sqrt(2*h/g) + sqrt(2*max(h-dy, 0)/g)
    forwardSpeed = min(修正后的XZ距离 / T, 21)
  目标先沿来向后退1米；原XZ距离不足1米或目标无效时前速为0。
  查询输出的Y明确为0，图只取水平速度长度，方向由CCT朝向决定。
  当目标高于设定顶点时，下降时间被钳为0，查询忽略求解器状态码，
  因而不能解释为“目标过高一定取消跳跃”。高度非正或重力Y非负时查询输出0。

  垂直起跳由Enemy preset实际注册的JumpExtension独立执行：
    launchComponent = CCT.up * sqrt(2 * length(movementInput.acceleration) * height)
  这里acceleration还包含世界因子；本角色没有另一普通Jump组件的半步重力修正。
  默认重力29、因子1、高度1时起跳分量幅度约7.616；普通Jump重力50时为10。
  这是公式推导，不是实机测量。高度setter忽略非正新值并保留旧值，0不能用来取消起跳。
  后续模式积分、平台运动和碰撞仍会改变最终轨迹。
  已导出的 AttackJumpStart/Loop/End 是跳跃攻击三段，不是普通移动跳跃动作。

动画配置与时间域
  默认装备分支 Idle/Walk/Run 局部倍率均为 1。
  Run 的 1 来自显式 FrameController；Idle、Walk 的 1 来自共享原生缺省分支。
  普通帧推进先累加再量化：
    next = FRINTA((current + localRate*contextRate*animationFrameDelta)*10000)/10000
  量化的是累加结果，不是先量化增量；冻结、绝对帧和全局同步另有分支。
  这不是所有状态最终倍率：上下文、角色时间缩放和运行时覆盖仍会影响播放。
  Idle 默认淡入 15 帧，从 Search 转入为 0 帧，从 Turn 转入为 10 帧。
  BattleIdle 淡入 10 帧；Walk 和 Run 都为 15 帧，不沿用波克布林的 5 帧。
  这里的帧是原动画时钟的 30 Hz 归一单位，15 帧按基准倍率换算为动画时间域的 0.5 秒。
  WalkBlendSeconds/RunBlendSeconds 属性按淡入帧数除以 30 返回基准秒数；
  实际墙钟持续时间受时间倍率及暂停影响。
  原生构造默认淡入曲线已确认，令t为钳制到[0,1]的归一淡入进度：
    t < 0.5: w = 2*t*t
    其他:    w = 1 - 2*(1-t)*(1-t)
  增量混合系数还计算1-(1-w_new)/(1-w_old)，结束分支单独处理；
  不能直接把w当每帧Lerp权重反复累加。运行时可切线性模式或覆盖淡入时长。

  movementSyncStartFrame=10 来自原Sync Start Frame，普通正向路径实际用于
  记录同步历史：normalizedHistory=min(currentFrame,10)/clipDuration。
  它不直接改currentFrame，不是强制第10帧起播。
  Run的InitialFrame=NormCurrent只在匹配anm_Run标签或同动画记录时继承：
    start = min(normalizedHistory * newClipDuration, newEndFrame)
  newEndFrame是解析后的有效结束帧；Run原配置-1回退为完整动画时长。
  无匹配回退StartFrame=0；单独的Walk历史不能因此被当作Run匹配历史。
  历史记录选择、缓存生命周期和完整骨骼混合链仍有未核实部分。
  60 Hz 是已导出曲线的采样率，和原 30 Hz 时间单位可以同时成立。
  素材没有烘焙原图动态播放倍率；普通移动速度也没有从动画长度反推。

动作引用
  Idle、BattleIdle、Walk、Run。
  AttackPunch、AttackOneHand、AttackHorn、Hit、Death、Find。
  GuardStart、GuardLoop、GuardHit。
  AttackJumpStart、AttackJumpLoop、AttackJumpEnd。
  武器和盾的模型不在本次素材中；Walk/Run 采用已经导出的原地版本。

来源与研究边界
  本角色 MovementParam、Actor/Physics/CCT 继承链、行动根图和 Zonau_Robot ASB
  都来自本地原游戏文件。原行动图明确调用与波克布林相同的 Walk/Run 模块；
  模块字节一致，部分公式和共享默认值复用同一构建已有的原生代码证据。
  SO 保存可研究的具体值；包路径、hash、节点和完整解码留在工程外的证据文件。
  这是静态资源与原生代码核查，未运行原游戏测量轨迹，也未穷尽全部状态覆盖。
  本轮补全了脱困局部计时、跳攻水平与垂直公式、同步记录的普通路径、
  默认淡入曲线及侧移响应限制。剩余重点是台阶阈值真正消费者、逃跑/举物等完整
  消费路径、特殊脱困模式启用者、动画缓存生命周期及完整碰撞/状态覆盖。
  没有添加未经证实的 Unity 加速度、制动或贴地默认值。

工作区证据（相对于 Unity 工程上一级）
  work/research/SoldierConstruct/Movement/Resources/evidence.json
  work/research/SoldierConstruct/Movement/ActionGraphs/MovementGraphEvidence.json
  work/research/SoldierConstruct/Movement/Animation/evidence.json
  work/research/SoldierConstruct/Movement/TuningEvidence.json：56 个 SO 字段逐项来源映射。
  work/research/SoldierConstruct/Movement/DeepAnalysis.txt：本轮结论与仍待研究的问题。
  DeepGround、DeepJump、DeepAnimation、DeepMovement下保存新函数证据及复验脚本。
  output/SoldierConstruct/UnityTuningValidation.json：默认值、资产值和 16 个引用的检查。
  各目录 Findings.txt 提供来源与参数关系说明。

复现参数资产
  Unity 已导入并成功编译对应类型后，在工作区运行：
    python3 scripts/asset_extraction/prepare_soldier_construct_tuning.py --apply --port 7800
  该命令将研究 SO 的数值重置为提取值，并绑定现有动作；自行调过的副本请另存。
  不带 --apply 时只重建工程外的值与来源文件，不修改 Unity 资产。
