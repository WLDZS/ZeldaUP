using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Zelda.Editor.Configs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Editor.Physics
{
    [CustomEditor(typeof(PhysicsPreview))]
    public sealed class PhysicsPreviewEditor : UnityEditor.Editor
    {
        // 场景手柄与编辑反馈
        private readonly BoxBoundsHandle boxHandle = new BoxBoundsHandle();
        private string error = "";

        // 当前目标与编辑权限
        private PhysicsPreview Preview => (PhysicsPreview)target;
        private bool CanEdit => !Application.isPlaying || Preview.Actor != null;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sourceConfig"), new GUIContent("配置 JSON（可选）"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("drawGizmos"), new GUIContent("绘制碰撞信息"));
            serializedObject.ApplyModifiedProperties();
            if (!CanEdit) EditorGUILayout.HelpBox("当前为联机场景。请退出 Play 后调整碰撞配置；场景盒子在进入 Play 或构建前导出，运行中的服务器需重新加载配置。", MessageType.Info);
            using (new EditorGUI.DisabledScope(!CanEdit))
            {
                var copy = JsonUtility.FromJson<ActorConfig>(JsonUtility.ToJson(Preview.Config));
                bool changed = false;
                foreach (var component in copy.Components.Where(c => PhysicsConfigGUI.IsPhysics(c.Type)))
                {
                    EditorGUILayout.Space(8);
                    EditorGUILayout.LabelField(Label(component.Type), EditorStyles.boldLabel);
                    changed |= PhysicsConfigGUI.Draw(component, () => { });
                }
                if (changed) Commit(copy);
                EditorGUILayout.Space(10);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(Preview.SourceConfig == null || Application.isPlaying))
                        if (GUILayout.Button("从 JSON 载入")) Commit(JsonUtility.FromJson<ActorConfig>(Preview.SourceConfig.text));
                    if (GUILayout.Button("保存配置 JSON")) SaveConfig();
                }
            }
            if (Preview.Actor != null)
            {
                var controller = Preview.Actor.Components.Get<CharacterControllerComp>();
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Actor 编号", Preview.Actor.Id.ToString());
                if (controller != null)
                {
                    EditorGUILayout.LabelField("接地", controller.IsGrounded.ToString());
                    EditorGUILayout.LabelField("碰撞方向", controller.LastMove.Flags.ToString());
                    EditorGUILayout.LabelField("求解达到上限", controller.LastMove.IterationLimit.ToString());
                }
            }
            string message = string.IsNullOrEmpty(error) ? Preview.ValidationMessage : error;
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Error);
            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox("黄色为胶囊，绿色为接触余量。Scene 中可拖中心、半径、高度和 Box 边框；位置使用物体的世界位置。", MessageType.None);
        }

        private static string Label(string type) => type == nameof(BoxColliderComp) ? "盒碰撞体"
            : type == nameof(CapsuleColliderComp) ? "胶囊碰撞体" : "胶囊角色控制器";

        private void Commit(ActorConfig value)
        {
            try
            {
                // 在提交 SerializedProperty 前做跨组件检查，失败不改变目标。
                value.ValidatePhysics();
                serializedObject.Update(); serializedObject.FindProperty("config").boxedValue = value;
                serializedObject.ApplyModifiedProperties(); Preview.NotifyChanged(false); Preview.RefreshVisual();
                SceneView.RepaintAll(); error = "";
            }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
            { error = exception.Message; }
        }

        private void SaveConfig()
        {
            try
            {
                Preview.ValidateConfig();
                string path = Preview.SourceConfig != null ? FileUtil.GetPhysicalPath(AssetDatabase.GetAssetPath(Preview.SourceConfig))
                    : EditorUtility.SaveFilePanel("保存 Actor 配置", Catalogs.ConfigBuildProcessor.ConfigDirectory + "/Actors", Preview.name, "json");
                if (string.IsNullOrEmpty(path)) return;
                File.WriteAllText(path, JsonUtility.ToJson(Preview.Config, true) + "\n"); AssetDatabase.Refresh();
                serializedObject.Update(); serializedObject.FindProperty("sourceConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(FileUtil.GetLogicalPath(path));
                serializedObject.ApplyModifiedProperties(); error = "";
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException) { error = exception.Message; }
        }

        private static void WriteBoxHandle(BoxColliderConfig value, Vector3 position, Vector3 center, Quaternion rotation, BoxBoundsHandle boxHandle)
        {
            // 拖动单侧边框也会移动手柄局部中心，必须经过绘制坐标系旋转后一起保存。
            Vector3 offset = center + rotation * boxHandle.center - position;
            value.CenterXRaw = PhysicsConfigGUI.Raw(offset.x); value.CenterYRaw = PhysicsConfigGUI.Raw(offset.y); value.CenterZRaw = PhysicsConfigGUI.Raw(offset.z);
            value.SizeXRaw = PhysicsConfigGUI.Raw(Mathf.Max(.0001f, boxHandle.size.x));
            value.SizeYRaw = PhysicsConfigGUI.Raw(Mathf.Max(.0001f, boxHandle.size.y));
            value.SizeZRaw = PhysicsConfigGUI.Raw(Mathf.Max(.0001f, boxHandle.size.z));
            PhysicsConfigGUI.SetRotation(value, rotation);
        }

        private void OnSceneGUI()
        {
            if (!CanEdit) return;
            var copy = JsonUtility.FromJson<ActorConfig>(JsonUtility.ToJson(Preview.Config));
            Vector3 position = Preview.Actor == null ? Preview.transform.position
                : PhysicsGizmos.Vector(Preview.Actor.Components.Get<TransformComp>()!.Position);
            if (DrawHandles(copy, position, boxHandle)) Commit(copy);
        }

        internal static bool DrawHandles(ActorConfig copy, Vector3 position, BoxBoundsHandle boxHandle, string componentType = null)
        {
            bool changed = false;
            foreach (var component in copy.Components)
            {
                if (componentType != null && component.Type != componentType) continue;
                if (component.Type == nameof(BoxColliderComp))
                {
                    var value = (component.BoxCollider ?? new BoxColliderConfig()).Clone();
                    var shape = value.CreateShape(new FixVector3(Fix64.FromFloat(position.x), Fix64.FromFloat(position.y), Fix64.FromFloat(position.z)));
                    Vector3 center = PhysicsGizmos.Vector(shape.Center);
                    Quaternion rotation = PhysicsGizmos.Rotation(shape.Rotation);
                    EditorGUI.BeginChangeCheck();
                    center = Handles.PositionHandle(center, rotation); rotation = Handles.RotationHandle(rotation, center);
                    using (new Handles.DrawingScope(Color.cyan, Matrix4x4.TRS(center, rotation, Vector3.one)))
                    {
                        boxHandle.center = Vector3.zero; boxHandle.size = PhysicsGizmos.Vector(shape.HalfExtents) * 2;
                        boxHandle.DrawHandle();
                    }
                    if (EditorGUI.EndChangeCheck())
                    {
                        WriteBoxHandle(value, position, center, rotation, boxHandle);
                        component.BoxCollider = value; changed = true;
                    }
                }
                if (component.Type == nameof(CapsuleColliderComp))
                {
                    var value = (component.CapsuleCollider ?? new CapsuleColliderConfig()).Clone();
                    Vector3 center = position + PhysicsConfigGUI.Vector(value.CenterXRaw, value.CenterYRaw, value.CenterZRaw);
                    float radius = Fix64.FromRaw(value.RadiusRaw).ToFloat(), height = Fix64.FromRaw(value.HeightRaw).ToFloat();
                    EditorGUI.BeginChangeCheck();
                    center = Handles.PositionHandle(center, Quaternion.identity);
                    radius = Handles.RadiusHandle(Quaternion.identity, center, radius);
                    Vector3 top = Handles.Slider(center + Vector3.up * (height * .5f), Vector3.up);
                    if (EditorGUI.EndChangeCheck())
                    {
                        radius = Mathf.Max(.0001f, radius); height = Mathf.Max(radius * 2, (top.y - center.y) * 2);
                        Vector3 offset = center - position;
                        value.CenterXRaw = PhysicsConfigGUI.Raw(offset.x); value.CenterYRaw = PhysicsConfigGUI.Raw(offset.y); value.CenterZRaw = PhysicsConfigGUI.Raw(offset.z);
                        value.RadiusRaw = PhysicsConfigGUI.Raw(radius); value.HeightRaw = PhysicsConfigGUI.Raw(height);
                        component.CapsuleCollider = value; changed = true;
                    }
                }
            }
            return changed;
        }
    }
}
