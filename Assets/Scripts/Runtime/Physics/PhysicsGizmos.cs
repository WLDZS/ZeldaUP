using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

/// <summary>只有此绘制后端把定点数据转成 Unity 浮点数。</summary>
public sealed class PhysicsGizmos : IPhysicsDebugDraw
{
    [NoAutoStaticsCleanup]
    public static readonly PhysicsGizmos Instance = new PhysicsGizmos();
    public static Vector3 Vector(FixVector3 v) => new Vector3(v.X.ToFloat(), v.Y.ToFloat(), v.Z.ToFloat());
    public static Quaternion Rotation(FixQuaternion q) => new Quaternion(q.X.ToFloat(), q.Y.ToFloat(), q.Z.ToFloat(), q.W.ToFloat());
    private static Color ColorOf(uint rgba) => new Color32((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

    public void Box(BoxShape shape, uint rgba)
    {
        Matrix4x4 matrix = Gizmos.matrix; Color color = Gizmos.color;
        try
        {
            Gizmos.color = ColorOf(rgba);
            Gizmos.matrix = Matrix4x4.TRS(Vector(shape.Center), Rotation(shape.Rotation), Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, Vector(shape.HalfExtents) * 2f);
        }
        finally { Gizmos.matrix = matrix; Gizmos.color = color; }
    }

    public void Capsule(CapsuleShape shape, uint rgba)
    {
        Matrix4x4 matrix = Gizmos.matrix; Color color = Gizmos.color;
        try
        {
            Gizmos.matrix = Matrix4x4.identity; Gizmos.color = ColorOf(rgba);
            Vector3 top = Vector(shape.Top), bottom = Vector(shape.Bottom);
            float radius = shape.Radius.ToFloat();
            const int segments = 32;
            for (int i = 0; i < segments; i++)
            {
                float a = 2 * Mathf.PI * i / segments, b = 2 * Mathf.PI * (i + 1) / segments;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                Vector3 q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * radius;
                Gizmos.DrawLine(top + p, top + q); Gizmos.DrawLine(bottom + p, bottom + q);
                float c = Mathf.PI * i / segments, d = Mathf.PI * (i + 1) / segments;
                foreach (Vector3 axis in new[] { Vector3.right, Vector3.forward })
                {
                    Gizmos.DrawLine(top + (axis * Mathf.Cos(c) + Vector3.up * Mathf.Sin(c)) * radius,
                        top + (axis * Mathf.Cos(d) + Vector3.up * Mathf.Sin(d)) * radius);
                    Gizmos.DrawLine(bottom + (axis * Mathf.Cos(c) - Vector3.up * Mathf.Sin(c)) * radius,
                        bottom + (axis * Mathf.Cos(d) - Vector3.up * Mathf.Sin(d)) * radius);
                }
            }
            foreach (Vector3 axis in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                Gizmos.DrawLine(top + axis * radius, bottom + axis * radius);
        }
        finally { Gizmos.matrix = matrix; Gizmos.color = color; }
    }

    public void Line(FixVector3 from, FixVector3 to, uint rgba)
    {
        Matrix4x4 matrix = Gizmos.matrix; Color color = Gizmos.color;
        try { Gizmos.matrix = Matrix4x4.identity; Gizmos.color = ColorOf(rgba); Gizmos.DrawLine(Vector(from), Vector(to)); }
        finally { Gizmos.matrix = matrix; Gizmos.color = color; }
    }
}
