using UnityEngine;

namespace Zelda.WalkTest
{
    [CreateAssetMenu(menuName = "Zelda/Walk tuning", fileName = "LinkWalkTuning")]
    public sealed class LinkWalkTuning : ScriptableObject
    {
        // Legacy reference values retained for serialized compatibility. Playback is driven
        // by measured speed / animation reference speed, not these two source multipliers.
        [HideInInspector]
        public float sourceWalkAnimationRate = 0.8999999761581421f;
        [HideInInspector]
        public float sourceRunAnimationRate = 1.5f;
        [HideInInspector]
        public float sourceRadiansToDegrees = 57.2957763671875f;

        [Header("移动速度（当前值由动画根位移推算）")]
        [InspectorName("行走速度 (m/s)")]
        [Tooltip("键盘普通移动的目标速度，也是手柄走跑分界速度。当前默认值为动画推算参考，尚未核实原版最终物理速度。修改后执行 Tools > Link > Apply movement tuning，同步动画混合阈值。")]
        [Min(0.1f)] public float walkSpeed = 1.5750479f;
        [InspectorName("跑步速度 (m/s)")]
        [Tooltip("按住 Shift 或左摇杆推满时的目标速度。当前默认值为动画推算参考。修改后应用配置以同步动画混合阈值。")]
        [Min(0.1f)] public float runSpeed = 5.5555515f;

        [Header("输入响应（Unity 调试值）")]
        [InspectorName("摇杆死区 (0–1)")]
        [Tooltip("摇杆幅度低于此值时不移动，剩余幅度重新映射到 0–1。相机右摇杆也使用此死区。")]
        [Range(0f, 0.5f)] public float stickDeadZone = 0.14f;
        [InspectorName("摇杆响应指数")]
        [Tooltip("对死区处理后的幅度取幂；大于 1 时小幅输入更缓，1 为线性。")]
        [Range(0.5f, 3f)] public float analogResponsePower = 1.25f;
        [InspectorName("摇杆走跑分界 (0–1)")]
        [Tooltip("使用过滤后的摇杆幅度。此值以内，目标速度从 0 映射到行走速度；超过后在行走速度与跑步速度之间插值。")]
        [Range(0.1f, 0.99f)] public float analogWalkLimit = 0.5f;

        [Header("速度响应（Unity 调试值）")]
        [InspectorName("加速度 (m/s²)")]
        [Tooltip("起步及提速时，水平速度向量每秒最多改变的量。数值越大，达到目标速度越快。尚未核实原版值。")]
        [Min(0.1f)] public float acceleration = 12f;
        [InspectorName("减速度 (m/s²)")]
        [Tooltip("松开移动或降低目标速度时的制动力度。越大，停下越快。尚未核实原版值。")]
        [Min(0.1f)] public float braking = 18f;
        [InspectorName("反向加速度 (m/s²)")]
        [Tooltip("当前速度与目标速度点积小于 0 时使用，优先于普通加速和减速；影响反向输入的响应。Unity 调试值。")]
        [Min(0.1f)] public float reversalAcceleration = 22f;

        [Header("身体转向与急转减速（Unity 调试值）")]
        [InspectorName("转向平滑时间 (s)")]
        [Tooltip("身体朝向跟随实际水平位移方向的平滑时间。越小，转身越快。")]
        [Range(0.01f, 0.5f)] public float turnSmoothTime = 0.075f;
        [InspectorName("最大转向速度 (°/s)")]
        [Tooltip("身体朝向平滑旋转的速度上限，与转向平滑时间共同影响转身。")]
        [Min(90f)] public float maxTurnSpeed = 1080f;
        [InspectorName("急转角度阈值 (°)")]
        [Tooltip("身体朝向与输入目标方向的夹角超过此值时，降低目标移动速度。")]
        [Range(60f, 180f)] public float pivotAngle = 110f;
        [InspectorName("急转速度倍率")]
        [Tooltip("触发急转时的目标速度乘数。1 表示不减速；越小，急转时减速越明显。")]
        [Range(0.1f, 1f)] public float pivotSpeedMultiplier = 0.45f;

        [Header("重力与地面（Unity 调试值）")]
        [InspectorName("重力加速度 (m/s²)")]
        [Tooltip("离地时向下累加速度，填正值。")]
        [Min(0.1f)] public float gravity = 24f;
        [InspectorName("最大下落速度 (m/s)")]
        [Tooltip("向下速度的上限，填正值；原先代码固定为 40。")]
        [Min(0.1f)] public float terminalFallSpeed = 40f;
        [InspectorName("贴地向下速度 (m/s)")]
        [Tooltip("已接地且向下运动时使用的小幅向下速度，帮助角色保持地面接触。")]
        [Min(0.1f)] public float groundStickSpeed = 2f;
        [InspectorName("可行走坡度 (°)")]
        [Tooltip("CharacterController 的坡度限制；重新进入 Play 时应用。")]
        [Range(10f, 65f)] public float slopeLimit = 45f;
        [InspectorName("最大台阶高度 (m)")]
        [Tooltip("CharacterController 的台阶高度；重新进入 Play 时应用。")]
        [Range(0.01f, 0.5f)] public float stepHeight = 0.28f;

        [Header("移动动画与步幅匹配")]
        [InspectorName("行走动画参考速度 (m/s)")]
        [Tooltip("行走动画按当前导入周期、以 1 倍速播放时对应的根位移速度。播放倍率 = 实际移动速度 / 混合后的动画参考速度。")]
        [Min(0.1f)] public float animationReferenceSpeed = 1.7500533f;
        [InspectorName("跑步动画参考速度 (m/s)")]
        [Tooltip("跑步动画以 1 倍速播放时的根位移参考速度。两个参考速度按走跑权重插值，用于减少滑步。")]
        [Min(0.1f)] public float runAnimationReferenceSpeed = 3.7037009f;
        [InspectorName("最低播放倍率")]
        [Tooltip("移动动画播放倍率的下限，原先代码固定为 0.08。Unity 调试值。")]
        [Min(0.01f)] public float minimumPlaybackRate = 0.08f;
        [InspectorName("最高播放倍率")]
        [Tooltip("移动动画播放倍率的上限，应不小于最低倍率；原先代码固定为 2.5。Unity 调试值。")]
        [Min(0.01f)] public float maximumPlaybackRate = 2.5f;
        [InspectorName("起步混合时间 (s)")]
        [Tooltip("Idle → Walk 状态的混合时间。修改后在非 Play 模式执行 Tools > Link > Apply movement tuning。Unity 调试值。")]
        [Range(0.02f, 0.4f)] public float startBlendSeconds = 0.10f;
        [InspectorName("停止混合时间 (s)")]
        [Tooltip("Walk → Idle 状态的混合时间。修改后应用配置，同步到 Animator。Unity 调试值。")]
        [Range(0.02f, 0.4f)] public float stopBlendSeconds = 0.12f;

        [Header("转弯动画")]
        [InspectorName("方向差更新的最小输入")]
        [Tooltip("幅度不超过此值时保留上一方向差。默认值已在原版输入写入路径核对；见 OriginalTurning.json。")]
        [Range(0f, 1f)] public float sourceTurnMinimumInput = 0.05000000074505806f;
        [InspectorName("方向差死区 (rad)")]
        [Tooltip("小于此角度时方向差归零。默认约 1°，已在原版写入路径核对。")]
        [Min(0f)] public float sourceTurnDeadZoneRadians = 0.01745329424738884f;
        [InspectorName("完全混入转弯动作的角度 (°)")]
        [Tooltip("转弯权重 = 方向差 / 此角度，限制在 -1 到 1；越小，相同转向时混入的动作越多。Unity 适配值。")]
        [Range(15f, 180f)] public float turnAnimationFullAngle = 90f;
        [InspectorName("转弯权重阻尼时间 (s)")]
        [Tooltip("Animator Turn 参数的平滑时间；越大，倾斜变化越缓。Unity 适配值。")]
        [Range(0f, 0.2f)] public float turnAnimationDampingSeconds = 0.05f;

        [Header("Cinemachine 相机（Unity 调试值）")]
        [InspectorName("初始相机距离 (m)")]
        [Tooltip("进入 Play 时应用；游戏中的滚轮缩放不会改写这份 SO。")]
        [Range(2f, 8f)] public float cameraDistance = 4.2f;
        [InspectorName("跟随阻尼 (X / Y / Z)")]
        [Tooltip("Cinemachine Third Person Follow 的各轴阻尼，进入 Play 时应用。")]
        public Vector3 cameraDamping = new Vector3(0.08f, 0.18f, 0.12f);
        [InspectorName("视野角度 (°)")]
        [Tooltip("Cinemachine 相机的视野角，进入 Play 时应用。")]
        [Range(35f, 85f)] public float cameraFieldOfView = 52f;
        [InspectorName("鼠标灵敏度 (°/pixel)")]
        [Range(0.01f, 1f)] public float mouseDegreesPerPixel = 0.12f;
        [InspectorName("右摇杆转镜速度 (°/s)")]
        [Min(10f)] public float stickLookDegreesPerSecond = 135f;
        [InspectorName("初始俯仰角 (°)")]
        [Tooltip("进入 Play 或按 R 复位时应用。")]
        [Range(0f, 60f)] public float initialPitch = 18f;
        [InspectorName("俯仰角范围 (°)")]
        [Tooltip("X 为最小俯仰角，Y 为最大俯仰角。")]
        public Vector2 pitchLimits = new Vector2(-30f, 65f);

    }
}
