using System;
using UnityEditor;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Editor.Physics;

namespace Zelda.Editor.Configs
{
    /// <summary>Actor 配置窗口和场景 Inspector 共用的物理参数编辑；仅在编辑边界量化。</summary>
    public static class PhysicsConfigGUI
    {
        public static bool IsPhysics(string type) => type == nameof(BoxColliderComp)
            || type == nameof(CapsuleColliderComp) || type == nameof(CharacterControllerComp);
        public static long Raw(double value) => Fix64.FromDecimal((decimal)value).RawValue;
        private static double Value(long raw) => Fix64.FromRaw(raw).ToDouble();
        public static Vector3 Vector(long x, long y, long z) => new Vector3((float)Value(x), (float)Value(y), (float)Value(z));

        public static bool Draw(CompConfig component, Action beforeChange)
        {
            if (!IsPhysics(component.Type)) return false;
            EditorGUI.BeginChangeCheck();
            try
            {
                if (component.Type == nameof(BoxColliderComp))
                {
                    var value = (component.BoxCollider ?? new BoxColliderConfig()).Clone();
                    Vector3 oldCenter = Vector(value.CenterXRaw, value.CenterYRaw, value.CenterZRaw);
                    Vector3 oldSize = Vector(value.SizeXRaw, value.SizeYRaw, value.SizeZRaw);
                    value.Enabled = EditorGUILayout.Toggle("启用碰撞", value.Enabled);
                    value.Categories = PhysicsLayerSettings.DrawMaskField("所属交互层", value.Categories);
                    var center = EditorGUILayout.Vector3Field("中心（米）", oldCenter);
                    var size = EditorGUILayout.Vector3Field("尺寸（米）", oldSize);
                    var q = new Quaternion((float)Value(value.RotationXRaw), (float)Value(value.RotationYRaw),
                        (float)Value(value.RotationZRaw), (float)Value(value.RotationWRaw));
                    var euler = EditorGUILayout.Vector3Field("旋转（度）", q.eulerAngles);
                    bool changed = EditorGUI.EndChangeCheck();
                    if (!changed) return false;
                    if (center != oldCenter) { value.CenterXRaw = Raw(center.x); value.CenterYRaw = Raw(center.y); value.CenterZRaw = Raw(center.z); }
                    if (size != oldSize) { value.SizeXRaw = Raw(size.x); value.SizeYRaw = Raw(size.y); value.SizeZRaw = Raw(size.z); }
                    if (euler != q.eulerAngles) SetRotation(value, Quaternion.Euler(euler)); value.Validate();
                    beforeChange(); component.BoxCollider = value;
                }
                else if (component.Type == nameof(CapsuleColliderComp))
                {
                    var value = (component.CapsuleCollider ?? new CapsuleColliderConfig()).Clone();
                    value.Categories = PhysicsLayerSettings.DrawMaskField("所属交互层", value.Categories);
                    Vector3 oldCenter = Vector(value.CenterXRaw, value.CenterYRaw, value.CenterZRaw);
                    var center = EditorGUILayout.Vector3Field("中心（米）", oldCenter);
                    double radius = EditorGUILayout.DoubleField("半径（米）", Value(value.RadiusRaw));
                    double height = EditorGUILayout.DoubleField("总高度（米）", Value(value.HeightRaw));
                    bool changed = EditorGUI.EndChangeCheck();
                    if (!changed) return false;
                    if (center != oldCenter) { value.CenterXRaw = Raw(center.x); value.CenterYRaw = Raw(center.y); value.CenterZRaw = Raw(center.z); }
                    if (radius != Value(value.RadiusRaw)) value.RadiusRaw = Raw(radius);
                    if (height != Value(value.HeightRaw)) value.HeightRaw = Raw(height); value.Validate();
                    beforeChange(); component.CapsuleCollider = value;
                }
                else
                {
                    var value = (component.CharacterController ?? new CharacterControllerConfig()).Clone();
                    double oldSlope = (float)(System.Math.Acos(System.Math.Clamp(Value(value.SlopeLimitCosRaw), 0, 1)) * 180 / System.Math.PI);
                    double skin = EditorGUILayout.DoubleField("接触余量（米）", Value(value.SkinWidthRaw));
                    double step = EditorGUILayout.DoubleField("台阶高度（米）", Value(value.StepOffsetRaw));
                    double slope = EditorGUILayout.Slider("坡度上限（度）", (float)oldSlope, 0, 89);
                    double probe = EditorGUILayout.DoubleField("贴地距离（米）", Value(value.GroundProbeDistanceRaw));
                    uint mask = PhysicsLayerSettings.DrawMaskField("阻挡交互层", value.CollisionMask);
                    bool changed = EditorGUI.EndChangeCheck();
                    if (!changed) return false;
                    if (skin != Value(value.SkinWidthRaw)) value.SkinWidthRaw = Raw(skin);
                    if (step != Value(value.StepOffsetRaw)) value.StepOffsetRaw = Raw(step);
                    if (slope != oldSlope) value.SlopeLimitCosRaw = Raw(System.Math.Cos(slope * System.Math.PI / 180));
                    if (probe != Value(value.GroundProbeDistanceRaw)) value.GroundProbeDistanceRaw = Raw(probe);
                    value.CollisionMask = mask; value.Validate();
                    beforeChange(); component.CharacterController = value;
                }
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
            { EditorGUILayout.HelpBox(exception.Message, MessageType.Error); return false; }
        }

        public static void SetRotation(BoxColliderConfig value, Quaternion q)
        {
            q.Normalize();
            value.RotationXRaw = Raw(q.x); value.RotationYRaw = Raw(q.y);
            value.RotationZRaw = Raw(q.z); value.RotationWRaw = Raw(q.w);
        }
    }
}
