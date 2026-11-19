using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 监听本地玩家或观战目标 View 的变化，将场景摄像机与参数交给所属 CameraProc。
/// 本组件的视角参数在绑定目标时传给 CameraProc；修改后重新启用组件即可应用。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera), typeof(PlayerInputReader))]
[DefaultExecutionOrder(-50)]
public sealed class CameraRig : MonoBehaviour
{
    // 场景绑定
    [SerializeField] private RootProcMono rootProc;
    [Header("玩家与观战")]
    [SerializeField, InspectorName("客户端")]
    [Tooltip("指定当前场景的 GameClient；本地玩家或存活观战目标就绪后自动绑定其 CameraTarget。")]
    private GameClient gameClient;

    // 视角参数
    [Header("鼠标视角")]
    [SerializeField, Min(0f), InspectorName("鼠标灵敏度（度/像素）")]
    [Tooltip("鼠标每移动 1 像素，视角旋转的角度。0.12 表示移动 100 像素旋转 12 度。鼠标输入已是本帧位移，不再乘帧时间。")]
    private float mouseDegreesPerPixel = 0.12f;

    [SerializeField, InspectorName("初始俯仰角（度）")]
    [Tooltip("启用相机时的上下视角。0 为水平，正值向下看，负值向上看；会限制在俯仰角范围内。")]
    private float initialPitch = 18f;

    [SerializeField, InspectorName("俯仰角范围（度）")]
    [Tooltip("X 为最小角度，Y 为最大角度。当前 -30 到 65：最多向上看 30 度，向下看 65 度；X 应小于或等于 Y。")]
    private Vector2 pitchLimits = new Vector2(-30f, 65f);

    // 以下参数与 sandBox001 的 Cinemachine 组件配置一致。
    // 它们保存在场景里，请直接在对应组件上调节；本脚本不会重复覆盖这些数值。
    //
    // 同物体的 CinemachineCamera（镜头）：
    //   Lens.FieldOfView = 52：垂直视野角，单位度；越大，能看到的范围越广。
    //   Lens.NearClipPlane = 0.08：近裁剪距离，单位米；更近的物体不会被绘制。
    //   Lens.FarClipPlane = 120：远裁剪距离，单位米；更远的物体不会被绘制。
    //
    // 同物体的 CinemachineThirdPersonFollow（第三人称跟随）：
    //   CameraDistance = 4.2：相机与跟随臂末端的距离，单位米。
    //   Damping = (0.08, 0.18, 0.12)：目标局部 X/Y/Z 轴的跟随阻尼时间，单位秒；
    //       数值越大，跟随越缓；0 表示立即跟随。
    //   ShoulderOffset = (0, 0, 0)：肩部相对目标的局部偏移，单位米；当前居中。
    //   VerticalArmLength = 0.15：从肩部到跟随臂末端的竖直距离，单位米。
    //   CameraSide = 0.5：相机左右侧位置，0 为左侧，1 为右侧，0.5 为居中。
    //   AvoidObstacles.Enabled = false：当前不使用 Unity 碰撞避障。
    //   CollisionFilter = 1：碰撞层掩码的第 0 位，表示只检测 Default 层。
    //   IgnoreTag = "Player"：忽略带 Player 标签的碰撞体。
    //   CameraRadius = 0.18：避障检测球半径，单位米；为镜头与障碍物留出空间。
    //   DampingIntoCollision = 0：遇到障碍时立即收近镜头，单位秒。
    //   DampingFromCollision = 0.25：障碍消失后恢复距离的阻尼时间，单位秒。
    //
    // Main Camera 上的 CinemachineBrain（把虚拟相机结果应用到主摄像机）：
    //   UpdateMethod / BlendUpdateMethod = LateUpdate：在本帧输入和视角更新之后更新相机。
    //   DefaultBlend = EaseInOut，0.2 秒：切换虚拟相机时使用缓入缓出的默认过渡。

    // 运行时相机
    private CinemachineCamera virtualCamera;
    private BattlePresentation battle;
    private CameraProc cameraSystem;
    private bool hasBoundTarget;

    private void OnEnable()
    {
        virtualCamera = GetComponent<CinemachineCamera>();
        cameraSystem = rootProc.Root.Camera;
        battle = gameClient.Root.Battle;
        battle.TargetViewChanged += OnLocalPlayerViewChanged;
        // View 可能已经创建；晚启用或重新启用相机时也能立即绑定。
        OnLocalPlayerViewChanged(battle.TargetView);
    }

    private void OnLocalPlayerViewChanged(PlayerView view)
    {
        if (view == null)
        {
            cameraSystem.Release(virtualCamera);
            return;
        }

        // 同一表现对象仅更换了逻辑实例时，镜头保留当前俯仰和跟随状态。
        if (cameraSystem.VirtualCamera == virtualCamera && virtualCamera.Follow == view.CameraTarget
            && virtualCamera.LookAt == view.CameraTarget) return;

        cameraSystem.Init(virtualCamera, view.CameraTarget,
            mouseDegreesPerPixel, pitchLimits, initialPitch, preserveAngles: hasBoundTarget);
        hasBoundTarget = true;
    }

    private void OnDisable()
    {
        if (battle != null) battle.TargetViewChanged -= OnLocalPlayerViewChanged;
        if (cameraSystem != null) cameraSystem.Release(virtualCamera);
        hasBoundTarget = false;
    }
}
