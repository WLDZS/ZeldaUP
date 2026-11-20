using Zelda.Core;
using System;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 相机管理器：读取输入黑板，控制跟随目标的视角。
/// 相机位置、阻尼和避障由 Cinemachine 计算。
/// </summary>
public sealed class CameraProc : SystemBaseProc, IFrameUpdate
{
    private readonly InputProc input;
    public override int UpdateOrder => -50;

    // 当前相机与环绕目标
    /// <summary>当前由管理器控制的 Cinemachine 虚拟相机。</summary>
    public CinemachineCamera VirtualCamera { get; private set; }

    // 环绕中心节点；使用世界旋转，让相机视角与角色身体朝向分开。
    private Transform orbitTarget;

    // 视角参数
    // 鼠标每移动 1 像素，对应的旋转角度。
    private float mouseDegreesPerPixel;
    // 俯仰角上下限：X 为最小值，Y 为最大值，单位度。
    private Vector2 pitchLimits;

    // 当前角度
    // 水平环绕角，单位度，限制在 [0, 360) 范围以避免持续累加。
    private float yaw;
    // 上下俯仰角，单位度；正值向下看，负值向上看。
    private float pitch;

    /// <summary>水平移动参考；未绑定时朝 +Z，解除相机绑定后保留最后的水平视角。</summary>
    public Vector3 MovementForward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

    /// <summary>材料投掷使用包含俯仰的瞄准方向，独立于水平移动参考。</summary>
    public Vector3 AimForward => Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;

    public CameraProc(InputProc input) => this.input = input;

    /// <summary>绑定场景相机和环绕中心，设置初始视角。</summary>
    /// <param name="camera">负责跟随、阻尼与避障的 Cinemachine 虚拟相机。</param>
    /// <param name="target">环绕中心，通常是角色下方层级中的 CameraTarget 子节点。</param>
    /// <param name="sensitivity">鼠标灵敏度，单位度/像素，应不小于 0。</param>
    /// <param name="limits">俯仰角范围，X 为最小角，Y 为最大角，单位度。</param>
    /// <param name="initialPitch">初始俯仰角，单位度；会限制在 limits 范围内。</param>
    /// <param name="preserveAngles">切换观战目标时保留当前观察方向。</param>
    public void Init(CinemachineCamera camera, Transform target,
        float sensitivity, Vector2 limits, float initialPitch, bool preserveAngles = false)
    {
        // 先完成场景对象读取与绑定；失败时不发布 Update 会继续使用的半初始化引用。
        float initialYaw = preserveAngles ? yaw : target.eulerAngles.y;
        float clampedPitch = Mathf.Clamp(preserveAngles ? pitch : initialPitch, limits.x, limits.y);
        camera.Follow = target;
        camera.LookAt = target;
        target.rotation = Quaternion.Euler(clampedPitch, initialYaw, 0f);
        // 重新绑定时丢弃上一帧的跟随状态，避免从旧位置缓慢拖到新目标。
        camera.PreviousStateIsValid = false;
        VirtualCamera = camera;
        orbitTarget = target;
        mouseDegreesPerPixel = sensitivity;
        pitchLimits = limits;
        yaw = initialYaw;
        pitch = clampedPitch;
    }

    /// <summary>每帧在输入读取之后、Cinemachine 更新之前调用一次。</summary>
    public void Update(TimeSpan elapsed)
    {
        if (VirtualCamera == null) return;
        if (orbitTarget == null)
        {
            Release(VirtualCamera);
            return;
        }
        // LookInput 已经是本帧鼠标位移或换算后的触摸位移，不乘 deltaTime。
        Vector2 delta = input.Blackboard.LookInput * mouseDegreesPerPixel;
        yaw = Mathf.Repeat(yaw + delta.x, 360f);
        // 鼠标向上移动时 Y 为正，减小俯仰角，让镜头向上看。
        pitch = Mathf.Clamp(pitch - delta.y, pitchLimits.x, pitchLimits.y);
        orbitTarget.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    /// <summary>场景组件停用时解除绑定，避免系统继续持有已销毁的场景对象。</summary>
    /// <param name="camera">申请释放的相机；只允许释放当前绑定的相机。</param>
    public void Release(CinemachineCamera camera)
    {
        if (VirtualCamera != camera)
            return;

        camera.Follow = null;
        camera.LookAt = null;
        camera.PreviousStateIsValid = false;
        VirtualCamera = null;
        orbitTarget = null;
    }

    protected internal override void Destroy()
    {
        if (VirtualCamera != null) Release(VirtualCamera);
    }
}
