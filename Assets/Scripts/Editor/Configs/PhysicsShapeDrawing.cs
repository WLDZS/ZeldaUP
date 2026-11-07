using UnityEditor;
using UnityEngine;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Editor.Configs
{
    internal static class PhysicsShapeDrawing
    {
        private static float F(long value) => Fix64.FromRaw(value).ToFloat();

        public static Matrix4x4 Matrix(Matrix4x4 anchor, bool followPosition, bool followRotation, PhysicsShapeData shape)
        {
            Vector3 position = followPosition ? (Vector3)anchor.GetColumn(3) : Vector3.zero;
            Quaternion rotation = followRotation ? Quaternion.LookRotation(anchor.GetColumn(2), anchor.GetColumn(1)) : Quaternion.identity;
            float scale = ((Vector3)anchor.GetColumn(0)).magnitude;
            return Matrix4x4.TRS(position, rotation, Vector3.one * scale) * Matrix4x4.TRS(
                new Vector3(F(shape.PositionXRaw), F(shape.PositionYRaw), F(shape.PositionZRaw)),
                new Quaternion(F(shape.RotationXRaw), F(shape.RotationYRaw), F(shape.RotationZRaw), F(shape.RotationWRaw)).normalized,
                Vector3.one);
        }

        public static void Draw(PhysicsShapeData shape)
        {
            if (shape.Shape == ShapeKind.Box)
                Handles.DrawWireCube(Vector3.zero, new Vector3(F(shape.SizeXRaw), F(shape.SizeYRaw), F(shape.SizeZRaw)));
            else if (shape.Shape == ShapeKind.Sphere)
            {
                float radius = F(shape.RadiusRaw);
                Handles.DrawWireDisc(Vector3.zero, Vector3.right, radius);
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, radius);
                Handles.DrawWireDisc(Vector3.zero, Vector3.forward, radius);
            }
            else if (shape.Shape == ShapeKind.Capsule)
            {
                float radius = F(shape.RadiusRaw);
                Vector3 direction = shape.Axis == 0 ? Vector3.right : shape.Axis == 2 ? Vector3.forward : Vector3.up;
                Vector3 side = shape.Axis == 0 ? Vector3.up : Vector3.right;
                Vector3 cross = Vector3.Cross(direction, side);
                float half = Mathf.Max(0, F(shape.HeightRaw) * .5f - radius);
                Vector3 top = direction * half, bottom = -top;
                Handles.DrawWireDisc(top, direction, radius);
                Handles.DrawWireDisc(bottom, direction, radius);
                foreach (Vector3 v in new[] { side, cross })
                {
                    Handles.DrawLine(top + v * radius, bottom + v * radius);
                    Handles.DrawLine(top - v * radius, bottom - v * radius);
                    Vector3 normal = Vector3.Cross(v, direction);
                    Handles.DrawWireArc(top, normal, v, 180, radius);
                    Handles.DrawWireArc(bottom, normal, -v, 180, radius);
                }
            }
        }
    }
}
