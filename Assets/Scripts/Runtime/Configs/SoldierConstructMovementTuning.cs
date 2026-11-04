using System;
using UnityEngine;

namespace Zelda.Characters
{
    // Data for Soldier Construct I (Enemy_Zonau_Robot_Junior); no movement driver attached.
    // Original-resource/native-default provenance: Characters/SoldierConstruct/Settings/README.txt.
    [CreateAssetMenu(menuName = "Zelda/Soldier Construct movement tuning", fileName = "SoldierConstructMovementTuning")]
    public sealed class SoldierConstructMovementTuning : ScriptableObject
    {
        public const float ReferenceFramesPerSecond = 30f;

        [Header("目标速度（原 Zonau_Robot MovementParam）")]
        [InspectorName("行走速度 (m/s)")]
        [Tooltip("WalkSpeed，经父行动图绑定 SpeedMps，按秒进行物理积分；实际速度仍受响应、碰撞及行动请求影响。")]
        [Min(0f)] public float walkSpeed = 3f;
        [InspectorName("跑步速度 (m/s)")]
        [Tooltip("RunSpeed=8.399999618530273；父行动图覆盖模块独立默认值3。")]
        [Min(0f)] public float runSpeed = 8.399999618530273f;
        [InspectorName("逃跑速度（原配置）")]
        [Tooltip("EscapeSpeed=9；逃跑状态的完整消费路径另行研究。")]
        [Min(0f)] public float escapeSpeed = 9f;
        [InspectorName("侧移速度（原配置）")]
        [Tooltip("StrafeSpeed=3.5，绑定侧移图 QueryApproachSpeedMinMax.DesiredSpeed；速度变化另有0.12响应和按目标速度计算的最小/最大步长限制。")]
        [Min(0f)] public float strafeSpeed = 3.5f;
        [InspectorName("后退速度（有符号）")]
        [Tooltip("WalkBackwardsSpeed=-3；驱动若已提供后退方向，应避免再次反向。")]
        public float backwardsSpeed = -3f;
        [InspectorName("举物行走速度（原配置）")]
        [Tooltip("LiftWalkSpeed=1.5；具体行动仍可能覆盖。")]
        [Min(0f)] public float liftWalkSpeed = 1.5f;

        [Header("移动响应与到达（原父行动图有效值）")]
        [InspectorName("行走速度逼近比例")]
        [Tooltip("v += (target-v)*(1-pow(1-r, dF))；dF=30*当前线程选中时钟的缩放秒数。不是固定加速度，也不能每个 Unity Update 固定 Lerp 0.1。")]
        [Range(0f, 1f)] public float walkSpeedApproachRatio = 0.10000000149011612f;
        [InspectorName("跑步速度逼近比例")]
        [Tooltip("Run.SpeedApproachRatio=0.1，与 Walk 使用同一时间归一化逼近函数。")]
        [Range(0f, 1f)] public float runSpeedApproachRatio = 0.10000000149011612f;
        [InspectorName("行走到达距离")]
        [Tooltip("ZonauRobot.action.root 节点79覆盖 DistanceSuccess=1；不能沿用模块默认0.5。属于行动完成阈值，路径/避障仍影响距离判断。")]
        [Min(0f)] public float walkArrivalDistance = 1f;
        [InspectorName("跑步到达距离")]
        [Tooltip("根图节点78覆盖 DistanceSuccess=1；不能沿用模块默认0.2。不是刹车加速度。")]
        [Min(0f)] public float runArrivalDistance = 1f;

        [Header("侧移响应（原 QueryApproachSpeedMinMax）")]
        [InspectorName("侧移速度逼近比例")]
        [Tooltip("侧移图节点4 ApproachRate=0.12。先算差值*(1-pow(1-r,dF))，再限制本次变化量；dF使用所选缩放时钟的30Hz归一帧量。")]
        [Range(0f, 1f)] public float strafeApproachRate = 0.11999999731779099f;
        [InspectorName("侧移最小变化比例")]
        [Tooltip("MinRate=0.01；最小变化幅度=abs(目标速度*MinRate)*dF，剩余差值更小时到达目标，零差值不动。目标3.5、dF=1时为0.035。")]
        [Range(0f, 1f)] public float strafeMinRate = 0.009999999776482582f;
        [InspectorName("侧移最大变化比例")]
        [Tooltip("MaxRate=0.1；最大变化幅度=abs(目标速度*MaxRate)*dF。目标3.5、dF=1时为0.35。正常配置MaxRate>=MinRate；目标为0时步长上下限都为0，不能当通用制动器。")]
        [Range(0f, 1f)] public float strafeMaxRate = 0.10000000149011612f;

        [Header("转向（角度配置经原生包装转换为弧度）")]
        [InspectorName("行走转向速度 (°/s)")]
        [Tooltip("WalkRotateSpeed=240；绑定及 pi/180 转换链已核实，消费端按秒推进，另有角速度逼近和角差限幅。")]
        [Min(0f)] public float walkTurnSpeed = 240f;
        [InspectorName("跑步转向速度 (°/s)")]
        [Tooltip("RunRotateSpeed=180；不是恒定每帧旋转量。")]
        [Min(0f)] public float runTurnSpeed = 180f;
        [InspectorName("逃跑转向速度（原角度配置）")]
        [Tooltip("EscapeRotateSpeed=600；保留原配置，不宣称各逃跑分支完整消费链已核实。")]
        [Min(0f)] public float escapeTurnSpeed = 600f;
        [InspectorName("后退转向速度（原角度配置）")]
        [Tooltip("WalkBackwardsRotateSpeed=450。")]
        [Min(0f)] public float backwardsTurnSpeed = 450f;
        [InspectorName("原地转向速度（原角度配置）")]
        [Tooltip("RotateSpeed=900；普通 Turn 与 QuickTurn 绑定此字段，其他行动有独立转向字段。")]
        [Min(0f)] public float turnSpeed = 900f;
        [InspectorName("行走转向响应比例")]
        [Tooltip("Walk.RotApproachRatio=0.14；先逼近角速度，再根据角差及步长限幅，不是 SmoothDamp 时间。")]
        [Range(0f, 1f)] public float walkRotationApproachRatio = 0.14000000059604645f;
        [InspectorName("跑步转向响应比例")]
        [Tooltip("Run.RotApproachRatio=0.14；与被父图覆盖的模块 RotSpeed 默认0.14是两个参数。")]
        [Range(0f, 1f)] public float runRotationApproachRatio = 0.14000000059604645f;
        [InspectorName("原地转向响应比例")]
        [Tooltip("Turn 包装图的响应配置0.16；与 Walk/Run 的0.14分开保存。")]
        [Range(0f, 1f)] public float turnResponseRatio = 0.1599999964237213f;
        [InspectorName("快速转向响应比例")]
        [Tooltip("QuickTurn 响应配置0.7；转向速度仍绑定 RotateSpeed。")]
        [Range(0f, 1f)] public float quickTurnResponseRatio = 0.699999988079071f;

        [Header("减速时的速度保留比例（按行动选择）")]
        [InspectorName("线速度保留：普通")]
        [Tooltip("vNext=v*pow(r,dF)，dF来自角色AIcontext的30Hz归一帧步长，不能无条件等同速度逼近时钟。r=0.7表示每归一帧保留70%，不是减少70%。仅在相应减速行动生效。")]
        [Range(0f, 1f)] public float linearVelocityReduceNormal = 0.699999988079071f;
        [InspectorName("线速度保留：强")]
        [Tooltip("原公共减速行动 Strength=1选择Strong；2选Normal；3选Weak；0不衰减。")]
        [Range(0f, 1f)] public float linearVelocityReduceStrong = 0.05000000074505806f;
        [InspectorName("线速度保留：弱")]
        [Tooltip("Weak=0.7；不能据此推断所有攻击、待机或松开输入都使用此比例。")]
        [Range(0f, 1f)] public float linearVelocityReduceWeak = 0.699999988079071f;
        [InspectorName("角速度保留：普通")]
        [Tooltip("omegaNext=omega*pow(r,dF)，区别于逼近目标角速度的响应比例。")]
        [Range(0f, 1f)] public float angularVelocityReduceNormal = 0.44999998807907104f;
        [InspectorName("角速度保留：强")]
        [Range(0f, 1f)] public float angularVelocityReduceStrong = 0.20000000298023224f;
        [InspectorName("角速度保留：弱")]
        [Range(0f, 1f)] public float angularVelocityReduceWeak = 0.699999988079071f;

        [Header("物理初始化与角色配置（状态可覆盖）")]
        [InspectorName("初始世界重力模长 (m/s²)")]
        [Tooltip("主世界初始化重力=(0,-29,0)，CCT初始化复制；状态可重设基础重力，世界还可能应用倍率。")]
        [Min(0f)] public float worldGravityMagnitude = 29f;
        [InspectorName("角色重力倍率")]
        [Tooltip("Zonau_Robot显式配置 GravityScale=1；有效重力由当前基础重力乘倍率得到。")]
        public float gravityScale = 1f;
        [InspectorName("原控制器最大坡角 (°)")]
        [Tooltip("Zonau_Robot显式 MaxSlopeAngle=75；原生初始化转弧度并存余弦，原爬坡算法与 Unity slopeLimit 并不等价。")]
        [Range(0f, 90f)] public float maximumSlopeAngle = 75f;
        [InspectorName("启用最大坡角接触（原开关）")]
        [Tooltip("Zonau_Robot显式 EnableMaxSlopeAngleContact=true；保留原开关，不代表Unity存在同名等价功能。")]
        public bool enableMaxSlopeAngleContact = true;
        [InspectorName("初始沿重力速度上限 (m/s)")]
        [Tooltip("同一CCT实现的构造默认200，限制沿重力投影速度；状态可覆盖，也有跳过限幅的模式。不是全状态恒定终端速度。")]
        [Min(0f)] public float initialMaxSpeedAlongGravity = 200f;

        [Header("普通跳跃（根图 Jump，区别于跳跃攻击）")]
        [InspectorName("普通跳跃重力模长 (m/s²)")]
        [Tooltip("根图节点77 JumpGravity=50。模块将当前重力方向*50交给基础重力setter，再乘GravityScale；默认倍率1时离场恢复入场重力。")]
        [Min(0f)] public float jumpGravityMagnitude = 50f;
        [InspectorName("普通跳跃高度配置")]
        [Tooltip("普通Jump节点77 JumpHeight=1；本角色使用JumpExtension，起跳分量=up*sqrt(2*当前加速度模长*height)。重力50、世界因子1时幅度为10；非正高度请求被忽略。")]
        [Min(0f)] public float jumpHeight = 1f;
        [InspectorName("普通跳跃速度上限配置")]
        [Tooltip("普通Jump节点77 MaxSpeed=21；仅保存本行动输入，不能作为全局速度上限。")]
        [Min(0f)] public float jumpMaxSpeed = 21f;

        [Header("跳跃攻击（使用当前 CCT 重力）")]
        [InspectorName("跳跃攻击高度配置")]
        [Tooltip("高度1由JumpExtension生成垂直起跳分量：up*sqrt(2*当前加速度模长*height)。默认重力29且世界因子1时约7.616m/s；独立水平查询读取当前重力Y，不套普通JumpGravity=50。非正高度请求被忽略。")]
        [Min(0f)] public float jumpAttackHeight = 1f;
        [InspectorName("跳跃攻击前向速度上限")]
        [Tooltip("水平查询时间T=sqrt(2h/g)+sqrt(2*max(h-dy,0)/g)，前速=min(修正XZ距离/T,21)；目标沿来向后退1米，原距离不足1米或目标无效则设0。查询输出Y=0，方向由CCT朝向决定，垂直起跳另算。碰撞仍影响最终轨迹。")]
        [Min(0f)] public float jumpAttackMaxForwardSpeed = 21f;

        [Header("地面处理（条件触发，非 Unity 台阶高度）")]
        [InspectorName("台阶墙判定阈值（原字段）")]
        [Tooltip("ThresholdStepHeightOffsetAsWall=1，继承Bokoblin。值与写入已核实；此前候选读取实际属于另一个独立对象，不能认作直接消费者。真正下游用法仍待追踪，不能解释为可跨越1米台阶或Unity stepOffset。")]
        [Min(0f)] public float thresholdStepHeightOffsetAsWall = 1f;
        [InspectorName("弹跳抑制 Y 阈值")]
        [Tooltip("继承EnemyBase ThresholdVelY=20；阈值还乘未缩放30Hz归一帧步长，条件成立才调整Y速度。Jump/FreeMove禁用，不是恒定贴地速度。")]
        [Min(0f)] public float bounceSuppressorThresholdVelY = 20f;
        [InspectorName("边缘脱困 Y 修正配置")]
        [Tooltip("ApplySpeedY=-5，经过接触/几何/探测/计时门禁后加到工作向量。普通系数0.5产生Y增量-2.5；特殊模式的合格分支系数0.25产生-1.25。方向项已清Y，不额外贡献Y。特殊模式的运行时启用者仍待核实。")]
        public float edgeUnstuckApplySpeedY = -5f;
        [InspectorName("边缘脱困方向修正配置")]
        [Tooltip("ApplySpeedXZ=0.5，乘归一化水平方向；另有worldUp与状态向量夹角<0.010122909的门禁，否则水平项为0。不是每次必有0.5水平量，也不是普通移动速度。")]
        [Min(0f)] public float edgeUnstuckApplySpeedXZ = 0.5f;
        [InspectorName("脱困探测终点向下偏移")]
        [Tooltip("RayCheckLength=2，end=P-localUp*2；另有起点偏移，并非射线总长。")]
        [Min(0f)] public float edgeUnstuckRayCheckLength = 2f;
        [InspectorName("脱困探测起点向上偏移")]
        [Tooltip("RayCheckYStartOffset=1，start=P+localUp*1，默认起终点间距3。")]
        [Min(0f)] public float edgeUnstuckRayStartOffset = 1f;
        [InspectorName("脱困探测高度差阈值")]
        [Tooltip("RayCheckYThresholdLength=0.1；命中且P.y-hit.y不超过此值时，本次返回/重置。还受其他条件影响。")]
        [Min(0f)] public float edgeUnstuckHeightThreshold = 0.10000000149011612f;
        [InspectorName("脱困条件等待量（原 DeltaFrame）")]
        [Tooltip("DeltaFrame=2是重置后的等待量。条件合格且剩余量>float epsilon时，减去所选缩放时钟的30Hz归一帧量并返回；下一次才修正。超时后连续合格更新继续修正，不周期重置。某些门禁失败才重置。")]
        [Min(0f)] public float edgeUnstuckDeltaFrames = 2f;

        [Header("默认装备分支的动画局部倍率")]
        [InspectorName("待机局部播放倍率")]
        [Tooltip("Wait节点101使用原生默认局部倍率1。普通推进先把局部倍率*上下文倍率*动画帧增量加到当前帧，再把累加结果量化至1e-4帧；冻结、绝对帧和全局同步有其他分支。")]
        [Min(0f)] public float idleAnimationRate = 1f;
        [InspectorName("行走局部播放倍率")]
        [Tooltip("Walk默认分支节点225无显式帧控制器，使用共享原生默认1。60Hz导出采样率不是原归一时间基准。")]
        [Min(0f)] public float walkAnimationRate = 1f;
        [InspectorName("跑步局部播放倍率")]
        [Tooltip("Run节点230的FrameController231显式配置1；不是所有运行状态最终播放速度恒定1。")]
        [Min(0f)] public float runAnimationRate = 1f;

        [Header("原 ASB 淡入与同步（30Hz 归一动画帧）")]
        [InspectorName("待机默认淡入帧")]
        [Tooltip("Wait默认分支15帧，基准动画时间0.5秒。原生默认曲线为分段二次缓入缓出，运行时可切线性或覆盖时长；不是Unity线性CrossFade。")]
        [Min(0f)] public float idleDefaultFadeFrames = 15f;
        [InspectorName("搜索后进入待机淡入帧")]
        [Tooltip("上一标签cmd_Search分支节点100：0帧；不是所有进入待机的统一配置。")]
        [Min(0f)] public float idleFromSearchFadeFrames = 0f;
        [InspectorName("转向后进入待机淡入帧")]
        [Tooltip("上一标签cmd_Turn分支节点102：10帧。")]
        [Min(0f)] public float idleFromTurnFadeFrames = 10f;
        [InspectorName("战斗待机淡入帧")]
        [Tooltip("BattleWait默认装备分支节点322：10帧。不能覆盖共用同一骨骼动作的其他ASB状态。")]
        [Min(0f)] public float battleIdleFadeFrames = 10f;
        [InspectorName("行走淡入帧")]
        [Tooltip("Walk默认装备分支节点225：15帧；原动画时间域0.5秒。")]
        [Min(0f)] public float walkFadeFrames = 15f;
        [InspectorName("跑步淡入帧")]
        [Tooltip("Run默认装备分支节点230：15帧；原动画时间域0.5秒。")]
        [Min(0f)] public float runFadeFrames = 15f;
        [InspectorName("移动同步历史帧上限（原 Sync Start Frame）")]
        [Tooltip("原配置10、Normalized=-1。普通正向路径记录min(当前帧,10)/动画时长；不直接改当前播放帧。Run的NormCurrent只在匹配anm_Run标签或同动画历史时继承进度，无匹配回退StartFrame=0；完整缓存生命周期仍待研究。")]
        [Min(0f)] public float movementSyncStartFrame = 10f;

        [Header("已导出的 Unity 动作引用（60Hz采样）")]
        [Tooltip("便于研究和后续驱动引用；赋值本身不会让当前预览Prefab自动移动或执行AI。")]
        public ExportedAnimations animations = new ExportedAnimations();

        public float WalkBlendSeconds => walkFadeFrames / ReferenceFramesPerSecond;
        public float RunBlendSeconds => runFadeFrames / ReferenceFramesPerSecond;

        [Serializable]
        public sealed class ExportedAnimations
        {
            public AnimationClip idle;
            public AnimationClip battleIdle;
            public AnimationClip walk;
            public AnimationClip run;
            public AnimationClip attackPunch;
            public AnimationClip hit;
            public AnimationClip death;
            public AnimationClip attackJumpStart;
            public AnimationClip attackJumpLoop;
            public AnimationClip attackJumpEnd;
            public AnimationClip guardStart;
            public AnimationClip guardLoop;
            public AnimationClip guardHit;
            public AnimationClip attackOneHand;
            public AnimationClip find;
            public AnimationClip attackHorn;
        }
    }
}
