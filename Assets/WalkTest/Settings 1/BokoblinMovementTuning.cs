using UnityEngine;

namespace Zelda.Characters
{
    // Data only: the current Bokoblin prefab has no movement motor.
    // Native evidence and scope: Assets/Characters/Bokoblin/Settings/README.txt.
    [CreateAssetMenu(menuName = "Zelda/Bokoblin movement tuning", fileName = "BokoblinMovementTuning")]
    public sealed class BokoblinMovementTuning : ScriptableObject
    {
        public const float ReferenceFramesPerSecond = 30f;

        [Header("目标速度（原 MovementParam）")]
        [InspectorName("行走速度 (m/s)")]
        [Tooltip("WalkSpeed=3。父图 SpeedMps 经公共移动函数写入 CCT 速度，秒制物理积分，无 /30 换算；碰撞和行动请求仍影响实际速度。")]
        [Min(0f)] public float walkSpeed = 3f;
        [InspectorName("跑步速度 (m/s)")]
        [Tooltip("RunSpeed=8.399999618530273。父行动图绑定到 Run 的 SpeedMps；不能用模块独立默认值 3 代替。")]
        [Min(0f)] public float runSpeed = 8.399999618530273f;
        [InspectorName("逃跑速度")]
        [Tooltip("MovementParam.EscapeSpeed 原配置值；逃跑状态的完整消费路径另行研究。")]
        [Min(0f)] public float escapeSpeed = 9f;
        [InspectorName("侧移速度")]
        [Tooltip("MovementParam.StrafeSpeed 原配置值。侧移动作另有 QueryApproachSpeedMinMax，不能直接套行走响应。")]
        [Min(0f)] public float strafeSpeed = 3f;
        [InspectorName("后退速度（有符号）")]
        [Tooltip("WalkBackwardsSpeed=-3。若驱动已提供后退方向，应取绝对值作为速率，避免再次反向。")]
        public float backwardsSpeed = -3f;
        [InspectorName("举物行走速度")]
        [Tooltip("LiftWalkSpeed=1.5。具体状态覆盖需结合行动图，不代表所有举物状态统一使用。")]
        [Min(0f)] public float liftWalkSpeed = 1.5f;

        [Header("速度响应（原行动模块默认配置）")]
        [InspectorName("行走速度逼近比例")]
        [Tooltip("Walk.SpeedApproachRatio=0.1。v += (target-v)*(1-pow(1-r, dtFrames))；dtFrames=30*缩放后的秒数。行动请求可覆盖比例，不是固定加速度。")]
        [Range(0f, 1f)] public float walkSpeedApproachRatio = 0.10000000149011612f;
        [InspectorName("跑步速度逼近比例")]
        [Tooltip("Run.SpeedApproachRatio=0.1。与 Walk 调用同一时间归一化逼近函数，不能每个 Unity Update 固定 Lerp 0.1。")]
        [Range(0f, 1f)] public float runSpeedApproachRatio = 0.10000000149011612f;
        [InspectorName("行走到达距离")]
        [Tooltip("Walk.DistanceSuccess=0.5。公共移动函数用距离比较判定行动完成；距离可受路径/避障计算影响。")]
        [Min(0f)] public float walkArrivalDistance = 0.5f;
        [InspectorName("跑步到达距离")]
        [Tooltip("Run.DistanceSuccess=0.2。行动完成阈值，不是刹车加速度或 CharacterController.skinWidth。")]
        [Min(0f)] public float runArrivalDistance = 0.20000000298023224f;

        [Header("转向（Walk / Run 单位链已核实）")]
        [InspectorName("行走转向速度 (°/s)")]
        [Tooltip("WalkRotateSpeed=240°/s。原 gdyml 解析器返回乘 pi/180 后的弧度指针，经黑板绑定到 Common.RotSpeed，最后按秒消费；完整链已核实。")]
        [Min(0f)] public float walkTurnSpeed = 240f;
        [InspectorName("跑步转向速度 (°/s)")]
        [Tooltip("RunRotateSpeed=180°/s，原生消费 pi rad/s。实际转向还经过角速度逼近与角差限幅，不代表始终按此速度旋转。")]
        [Min(0f)] public float runTurnSpeed = 180f;
        [InspectorName("逃跑转向速度")]
        [Tooltip("MovementParam.EscapeRotateSpeed=600，保留原角度配置。")]
        [Min(0f)] public float escapeTurnSpeed = 600f;
        [InspectorName("后退转向速度")]
        [Tooltip("MovementParam.WalkBackwardsRotateSpeed=450。")]
        [Min(0f)] public float backwardsTurnSpeed = 450f;
        [InspectorName("通用转向速度")]
        [Tooltip("MovementParam.RotateSpeed=900。各行动选择不同字段，不表示全部状态都按此值转动。")]
        [Min(0f)] public float turnSpeed = 900f;
        [InspectorName("行走转向响应比例")]
        [Tooltip("Walk.RotApproachRatio=0.14。先逼近角速度，再按角差及时间步长限制本次转角，不是 SmoothDamp 平滑时间。")]
        [Range(0f, 1f)] public float walkRotationApproachRatio = 0.14000000059604645f;
        [InspectorName("跑步转向响应比例")]
        [Tooltip("Run.RotApproachRatio=0.14。模块独立 RotSpeed 默认也为 0.14，但父行动图会覆盖 RotSpeed，两者不可混淆。")]
        [Range(0f, 1f)] public float runRotationApproachRatio = 0.14000000059604645f;

        [Header("速度保留比例（原减速行动，按状态选择）")]
        [InspectorName("线速度保留：普通")]
        [Tooltip("ReduceVelocity 行动：vNext=v*pow(r, dtFrames)。普通 r=0.1，每个归一帧保留 10%，不是每次更新减少 10%。")]
        [Range(0f, 1f)] public float linearVelocityReduceNormal = 0.10000000149011612f;
        [InspectorName("线速度保留：强")]
        [Tooltip("Strength=1 选 Strong=0.05；2 选 Normal；3 选 Weak；0 为 1（不衰减）。")]
        [Range(0f, 1f)] public float linearVelocityReduceStrong = 0.05000000074505806f;
        [InspectorName("线速度保留：弱")]
        [Tooltip("Weak=0.7。普通攻击图减速节点选择 Weak；Wait 图还有直接设速度为 0 的分支，不能统一套此公式。")]
        [Range(0f, 1f)] public float linearVelocityReduceWeak = 0.699999988079071f;
        [InspectorName("角速度保留：普通")]
        [Tooltip("omegaNext=omega*pow(r, dtFrames)，对角速度向量逐分量应用。与 RotApproachRatio 的速度逼近不同。")]
        [Range(0f, 1f)] public float angularVelocityReduceNormal = 0.44999998807907104f;
        [InspectorName("角速度保留：强")]
        [Tooltip("原 AngularVelReduceRatioStrong=0.2；Strength=1。")]
        [Range(0f, 1f)] public float angularVelocityReduceStrong = 0.20000000298023224f;
        [InspectorName("角速度保留：弱")]
        [Tooltip("原 AngularVelReduceRatioWeak=0.7；Strength=3。")]
        [Range(0f, 1f)] public float angularVelocityReduceWeak = 0.699999988079071f;

        [Header("原版物理（初始化值，状态可覆盖）")]
        [InspectorName("世界重力模长 (m/s²)")]
        [Tooltip("游戏初始化主世界重力=(0,-29,0)，CCT 初始化时复制。已闭环到秒制物理时间；普通 Jump 模块会另设重力，不是全状态恒定值。")]
        [Min(0f)] public float worldGravityMagnitude = 29f;
        [InspectorName("角色重力倍率")]
        [Tooltip("CharacterControllerParam.GravityScale 构造默认=1，Bokoblin/EnemyBase 未覆盖。有效重力=当前基础重力*此倍率；基础重力初始来自世界，动作可重设，物理世界还可施加额外倍率。")]
        public float gravityScale = 1f;
        [InspectorName("普通跳跃重力模长 (m/s²)")]
        [Tooltip("根图普通 Jump 模块绑定 JumpGravity=50。更新时 normalize(当前有效重力)*50 交给基础重力 setter，再乘 GravityScale。离开时传回入场保存的有效重力；默认倍率1时恢复原向量。不代表全部 JumpAttack。")]
        [Min(0f)] public float jumpGravityMagnitude = 50f;
        [InspectorName("原控制器最大坡角 (°)")]
        [Tooltip("MaxSlopeAngle 构造默认=75，初始化时转弧度并存 cos(angle)。原地面模式为 Acceleration；直接赋给 Unity slopeLimit 不保证相同爬坡行为。")]
        [Range(0f, 90f)] public float maximumSlopeAngle = 75f;
        [InspectorName("初始沿重力速度上限 (m/s)")]
        [Tooltip("CCT 状态构造默认=200；限制 dot(velocity, gravityDirection)，保留垂直于重力的分量。动作可覆盖，亦有倍率和跳过限幅的模式，不是所有状态恒定的终端速度。")]
        [Min(0f)] public float initialMaxSpeedAlongGravity = 200f;

        [Header("原版地面参数（条件处理，非 Unity 台阶高度）")]
        [InspectorName("台阶墙判定阈值（原字段）")]
        [Tooltip("ThresholdStepHeightOffsetAsWall=1，Bokoblin 覆盖父值0.2。原值及写入 CCT 已核实，下游读取对象的归属尚未闭环。不能解释为可跨越1米台阶，也不能直接赋给 Unity stepOffset。")]
        [Min(0f)] public float thresholdStepHeightOffsetAsWall = 1f;
        [InspectorName("弹跳抑制 Y 阈值")]
        [Tooltip("BounceSuppressor.ThresholdVelY=20，来自 EnemyBase。比较阈值=此值*未缩放30Hz归一帧步长；满足条件时调整正/负Y。Jump、FreeMove 禁用，不是恒定向下速度。")]
        [Min(0f)] public float bounceSuppressorThresholdVelY = 20f;

        [Header("原版地面边缘脱困（原生默认，条件触发）")]
        [InspectorName("脱困 Y 修正配置")]
        [Tooltip("GroundEdgeUnstucker.ApplySpeedY 原生默认=-5。通过模式、接触、射线和计时门禁后，Y项还乘条件系数（默认0.5、特殊分支0.25），并叠加方向修正。不是每帧设置 Y=-5。")]
        public float edgeUnstuckApplySpeedY = -5f;
        [InspectorName("脱困方向修正配置")]
        [Tooltip("GroundEdgeUnstucker.ApplySpeedXZ 原生默认=0.5。乘选中的修正方向后，与条件Y项合成；并非普通移动速度。")]
        [Min(0f)] public float edgeUnstuckApplySpeedXZ = 0.5f;
        [InspectorName("探测终点向下偏移")]
        [Tooltip("RayCheckLength 原生默认=2。end=P-localUp*此值；射线起点另有向上偏移，所以不是整条射线总长度。")]
        [Min(0f)] public float edgeUnstuckRayCheckLength = 2f;
        [InspectorName("探测起点向上偏移")]
        [Tooltip("RayCheckYStartOffset 原生默认=1。start=P+localUp*此值；默认起终点相距3个原世界单位。")]
        [Min(0f)] public float edgeUnstuckRayStartOffset = 1f;
        [InspectorName("探测高度差阈值")]
        [Tooltip("RayCheckYThresholdLength 原生默认=0.1。射线命中且 P.y-hit.y<=此值时，本次返回/重置；其他接触和模式条件仍适用。")]
        [Min(0f)] public float edgeUnstuckHeightThreshold = 0.10000000149011612f;
        [InspectorName("脱困计时配置（原 DeltaFrame）")]
        [Tooltip("GroundEdgeUnstucker.DeltaFrame 原生默认=2，写入辅助计时器重置值。完整计时器语义尚未核实，不能直接解释为每2帧必触发。")]
        [Min(0f)] public float edgeUnstuckDeltaFrames = 2f;

        [Header("移动动画（普通无武器 Walk / Run）")]
        [InspectorName("行走局部播放倍率")]
        [Tooltip("无显式 FrameController 时，原生帧控制器初始化倍率=1。还受角色/动画上下文倍率影响，不保证所有状态最终速率为 1。")]
        [Min(0.01f)] public float walkAnimationRate = 1f;
        [InspectorName("跑步局部播放倍率")]
        [Tooltip("原生默认局部倍率=1。导出 Run 周期 17/30 秒；FBX 的 60 Hz 采样与原生 30Hz 归一时间基准是不同概念。")]
        [Min(0.01f)] public float runAnimationRate = 1f;
        [InspectorName("移动动画淡入（归一帧）")]
        [Tooltip("原 ASB 普通无武器 Walk/Run：Fade In Frame=5。原生淡入速率为 1/F，按动画归一帧推进，曲线还受模式位影响，不能等同 Unity 线性 CrossFade。")]
        [Min(0f)] public float movementFadeFrames = 5f;

        // Duration in the animation time domain; actor speed/pause still applies.
        public float MovementBlendSeconds => movementFadeFrames / ReferenceFramesPerSecond;

        // Legacy Unity guesses retained for serialized-data/API compatibility only.
        // These are not verified original parameters and have no current consumer.
        [HideInInspector] public float acceleration = 12f;
        [HideInInspector] public float braking = 18f;
        [HideInInspector] public float reversalAcceleration = 22f;
        [HideInInspector] public float gravity = 24f;
        [HideInInspector] public float terminalFallSpeed = 40f;
        [HideInInspector] public float groundStickSpeed = 2f;
        [HideInInspector] public float slopeLimit = 45f;
        [HideInInspector] public float stepHeight = 0.28f;
        [HideInInspector] public float movementBlendSeconds = 5f / 30f;
    }
}
