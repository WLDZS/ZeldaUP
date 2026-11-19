using System;
using UnityEngine;

/// <summary>原版肩袖曲线的表现层移植；由布料代理在采样之前调用。</summary>
/// <remarks>曲线取自原资源；角分解、输出相加及旋转组合为当前近似，尚未证明与原生公式完全相同。</remarks>
public sealed class ClothPoseDriver : MonoBehaviour
{
    [Serializable]
    public struct Driver
    {
        public Transform Bone, Basis;
        public Quaternion BaseRotation;
    }

    [Serializable]
    public struct Pose
    {
        public Transform Bone, Basis;
        public Vector3 BasePosition;
        public Quaternion BaseRotation;
        public int Roll, BendH, BendV, TranslateX, TranslateY, TranslateZ;
        public bool WritePosition, WriteRotation;
    }

    [Serializable]
    public struct Connection
    {
        public int Driver, Attribute;
        public AnimationCurve Curve;
    }

    [Serializable]
    public struct Output
    {
        public int First, Second;
    }

    public Driver[] Drivers = Array.Empty<Driver>();
    public Pose[] Poses = Array.Empty<Pose>();
    public Connection[] Connections = Array.Empty<Connection>();
    public Output[] Outputs = Array.Empty<Output>();
    private Vector3[] angles;

    private void Awake() => Initialize();
    public void Initialize() => angles = new Vector3[Drivers.Length];

    // 外部统一顺序：恢复衣骨绑定姿态 → ApplyPose → 读取蒙皮代理 → 布料模拟。
    // 每帧完整赋值，不依赖上一帧的布料输出，也不做会造成累计偏差的增量修正。
    public void ApplyPose()
    {
        for (int i = 0; i < Drivers.Length; i++)
        {
            var driver = Drivers[i];
            var relative = Quaternion.Inverse(driver.Basis.rotation) * driver.Bone.rotation;
            angles[i] = Decompose(Quaternion.Inverse(driver.BaseRotation) * Mirror(relative));
        }

        foreach (var pose in Poses)
        {
            if (pose.WritePosition)
            {
                var translate = pose.BasePosition + new Vector3(Evaluate(pose.TranslateX),
                    Evaluate(pose.TranslateY), Evaluate(pose.TranslateZ));
                pose.Bone.position = pose.Basis.TransformPoint(Mirror(translate));
            }
            if (pose.WriteRotation)
            {
                var rotate = pose.BaseRotation
                    * Quaternion.AngleAxis(Evaluate(pose.BendH) * Mathf.Rad2Deg, Vector3.up)
                    * Quaternion.AngleAxis(Evaluate(pose.BendV) * Mathf.Rad2Deg, Vector3.forward)
                    * Quaternion.AngleAxis(Evaluate(pose.Roll) * Mathf.Rad2Deg, Vector3.right);
                pose.Bone.rotation = pose.Basis.rotation * Mirror(rotate);
            }
        }
    }

    private float Evaluate(int index)
    {
        if (index < 0) return 0;
        var output = Outputs[index];
        return EvaluateConnection(output.First) + EvaluateConnection(output.Second);
    }

    private float EvaluateConnection(int index)
    {
        if (index < 0) return 0;
        var connection = Connections[index];
        return connection.Curve.Evaluate(angles[connection.Driver][connection.Attribute]);
    }

    private static Vector3 Decompose(Quaternion rotation)
    {
        var aim = rotation * Vector3.right;
        float horizontal = Mathf.Atan2(-aim.z, aim.x);
        float vertical = Mathf.Asin(Mathf.Clamp(aim.y, -1, 1));
        var swing = Quaternion.AngleAxis(horizontal * Mathf.Rad2Deg, Vector3.up)
            * Quaternion.AngleAxis(vertical * Mathf.Rad2Deg, Vector3.forward);
        var twist = Quaternion.Inverse(swing) * rotation;
        float roll = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(twist.x, twist.w) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        return new Vector3(roll, horizontal, vertical);
    }

    private static Vector3 Mirror(Vector3 value) => new Vector3(-value.x, value.y, value.z);
    private static Quaternion Mirror(Quaternion value) => new Quaternion(value.x, -value.y, -value.z, value.w);
}
