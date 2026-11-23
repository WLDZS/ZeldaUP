using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zelda.Editor.Physics;
using Zelda.Editor.Preview;
using Zelda.Editor.Skills;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Editor.Configs
{
    internal sealed class ActorConfigPreview : IDisposable
    {
        private readonly ActorConfigWindow owner;
        private readonly ModelPreviewViewport viewport = new();
        private readonly BoxBoundsHandle boxHandle = new();
        private readonly List<Mesh> ownedMeshes = new();
        private GameObject model, prefab;
        private Bounds bounds;
        private string configName;
        private string referenceStatus = "";
        private bool disposed;
        public string Status { get; private set; } = "";

        public ActorConfigPreview(ActorConfigWindow owner) => this.owner = owner;

        public void Refresh(bool reloadModel = false)
        {
            Status = "";
            try
            {
                string key = owner.Config.Components.FirstOrDefault(c => c.Type == nameof(PrefabComp))?.Prefab?.PrefabKey ?? "";
                string path = AssetDatabase.GUIDToAssetPath(key);
                var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
                bool reframe = configName != owner.ConfigName || asset != prefab || reloadModel;
                if (asset != prefab || reloadModel || configName != owner.ConfigName) BuildModel(asset);
                Status = referenceStatus;

                bool hasBounds = false;
                bounds = default;
                void Include(Bounds value)
                {
                    if (hasBounds) bounds.Encapsulate(value);
                    else { bounds = value; hasBounds = true; }
                }
                if (model != null)
                    foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>()) Include(renderer.bounds);
                foreach (CompConfig component in owner.Config.Components)
                {
                    Aabb? box = component.Type == nameof(BoxColliderComp)
                        ? (component.BoxCollider ?? new BoxColliderConfig()).CreateShape(FixVector3.Zero).Bounds
                        : component.Type == nameof(CapsuleColliderComp)
                            ? (component.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(FixVector3.Zero).Bounds : null;
                    if (!box.HasValue) continue;
                    Vector3 min = PhysicsGizmos.Vector(box.Value.Min), max = PhysicsGizmos.Vector(box.Value.Max);
                    Include(new Bounds((min + max) * .5f, max - min));
                }
                if (!hasBounds) bounds = new Bounds(Vector3.up, Vector3.one * 2);
                viewport.SetGroundHeight(owner.Config.Components.Any(component => component.Type == nameof(ItemComp))
                    ? bounds.min.y : 0f);
                configName = owner.ConfigName;
                if (reframe) FrameModel();
            }
            catch (Exception error) when (error is ArgumentException || error is OverflowException)
            {
                Status = error.Message;
            }
        }

        public void FrameModel() => viewport.Frame(bounds);

        public void Draw(Rect rect)
        {
            string selected = owner.SelectedComponentType;
            bool editable = selected == nameof(BoxColliderComp) || selected == nameof(CapsuleColliderComp);
            viewport.Draw(rect, DrawOverlay, editable);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            ClearMeshes();
            viewport.Dispose();
        }

        private void BuildModel(GameObject asset)
        {
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            ClearMeshes();
            prefab = asset;
            referenceStatus = "";
            if (asset == null) return;
            var matches = AssetDatabase.FindAssets("t:SkillPreviewProfile")
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>)
                .Where(p => p != null && p.ActorConfig != null && !string.IsNullOrEmpty(owner.ConfigPath)
                    && Path.GetFullPath(FileUtil.GetPhysicalPath(AssetDatabase.GetAssetPath(p.ActorConfig))) == Path.GetFullPath(owner.ConfigPath)).ToArray();
            var primaryProfiles = matches.Where(profile => !profile.PreviewOnly).ToArray();
            if (primaryProfiles.Length > 0) matches = primaryProfiles;
            referenceStatus = matches.Length > 1 ? "多个预览配置关联此 Actor，显示预制体静态姿态。"
                : matches.Length == 0 ? "未关联预览配置，显示预制体静态姿态。" : "";
            SkillPreviewProfile profile = matches.Length == 1 ? matches[0] : null;
            if (profile != null && profile.Prefab != asset)
            { referenceStatus = "预览配置模型与 Actor 模型不一致，显示预制体静态姿态。"; profile = null; }
            if (profile != null && profile.ReferenceClip == null)
                referenceStatus = "预览配置没有参考动画，显示预制体静态姿态。";
            var source = (GameObject)PrefabUtility.InstantiatePrefab(asset, viewport.Renderer.camera.scene);
            try
            {
                foreach (var behaviour in source.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var item in source.GetComponentsInChildren<Animator>(true)) item.enabled = false;
                foreach (var cloth in source.GetComponentsInChildren<Cloth>(true)) cloth.enabled = false;
                if (profile != null && profile.ReferenceClip != null)
                {
                    var animator = source.GetComponentInChildren<Animator>(true);
                    if (animator == null) referenceStatus = "预览模型没有 Animator，显示预制体静态姿态。";
                    else profile.ReferenceClip.SampleAnimation(animator.gameObject, Mathf.Clamp01(profile.ReferencePhase) * profile.ReferenceClip.length);
                }
                model = CreateObject("模型 · " + asset.name);
                model.transform.localScale = source.transform.localScale;
                var transforms = new Dictionary<Transform, Transform> { { source.transform, model.transform } };
                Transform CopyTransform(Transform original)
                {
                    if (transforms.TryGetValue(original, out Transform target)) return target;
                    target = CreateObject(original.name).transform;
                    target.SetParent(CopyTransform(original.parent), false);
                    target.localPosition = original.localPosition; target.localRotation = original.localRotation; target.localScale = original.localScale;
                    transforms.Add(original, target); return target;
                }
                foreach (Transform bone in source.GetComponentsInChildren<Transform>(true)) CopyTransform(bone);
                foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    Mesh mesh;
                    if (renderer is SkinnedMeshRenderer skinned)
                    {
                        mesh = new Mesh { name = "预览 · " + renderer.name, hideFlags = HideFlags.HideAndDontSave };
                        ownedMeshes.Add(mesh); skinned.BakeMesh(mesh);
                    }
                    else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter)) mesh = filter.sharedMesh;
                    else continue;
                    if (mesh == null) continue;
                    var target = CopyTransform(renderer.transform).gameObject;
                    target.AddComponent<MeshFilter>().sharedMesh = mesh;
                    target.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        private GameObject CreateObject(string name)
        {
            var result = new GameObject(name) { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            SceneManager.MoveGameObjectToScene(result, viewport.Renderer.camera.scene);
            return result;
        }

        private void ClearMeshes()
        {
            foreach (Mesh mesh in ownedMeshes) UnityEngine.Object.DestroyImmediate(mesh);
            ownedMeshes.Clear();
        }

        private void DrawOverlay()
        {
            if (owner == null) return;
            string selected = owner.SelectedComponentType;
            CompareFunction previous = Handles.zTest;
            try
            {
                Handles.zTest = CompareFunction.Always;
                if (selected == nameof(HurtboxComp)) DrawHurtboxes();
                foreach (CompConfig component in owner.Config.Components)
                {
                    if (component.Type != selected) continue;
                    if (component.Type == nameof(BoxColliderComp))
                    {
                        var value = component.BoxCollider ?? new BoxColliderConfig();
                        BoxShape shape = value.CreateShape(FixVector3.Zero);
                        using (new Handles.DrawingScope(value.Enabled ? Color.cyan : Color.gray,
                            Matrix4x4.TRS(PhysicsGizmos.Vector(shape.Center), PhysicsGizmos.Rotation(shape.Rotation), Vector3.one)))
                            Handles.DrawWireCube(Vector3.zero, PhysicsGizmos.Vector(shape.HalfExtents) * 2);
                    }
                    else if (component.Type == nameof(CapsuleColliderComp))
                    {
                        var shape = (component.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(FixVector3.Zero);
                        DrawCapsule(shape, Color.yellow);
                    }
                    else if (component.Type == nameof(CharacterControllerComp))
                    {
                        var capsule = owner.Config.Components.FirstOrDefault(c => c.Type == nameof(CapsuleColliderComp));
                        if (capsule != null)
                            DrawCapsule((capsule.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(FixVector3.Zero)
                                .Inflated((component.CharacterController ?? new CharacterControllerConfig()).SkinWidth),
                                new Color(.3f, .9f, .6f, .7f));
                    }
                }
                if (selected != nameof(BoxColliderComp) && selected != nameof(CapsuleColliderComp)) return;
                var copy = JsonUtility.FromJson<ActorConfig>(JsonUtility.ToJson(owner.Config));
                if (PhysicsPreviewEditor.DrawHandles(copy, Vector3.zero, boxHandle, selected)) owner.ApplyPreviewConfig(copy);
            }
            catch (Exception error) when (error is ArgumentException || error is OverflowException)
            {
                Status = error.Message;
            }
            finally { Handles.zTest = previous; }
        }

        private void DrawHurtboxes()
        {
            if (model == null) return;
            var shapes = PhysicsConfigFiles.LoadShapes();
            foreach (var component in owner.Config.Components)
            {
                if (component.Type != nameof(HurtboxComp) || component.Hurtbox?.Bodies == null) continue;
                foreach (var body in component.Hurtbox.Bodies)
                {
                    if (!shapes.TryGetValue(body.ShapeKey ?? "", out var shape)) continue;
                    Transform anchor = string.IsNullOrEmpty(body.AnchorPath) ? model.transform : model.transform.Find(body.AnchorPath);
                    if (anchor == null) continue;
                    Matrix4x4 actor = Matrix4x4.TRS(model.transform.position, model.transform.rotation, Vector3.one);
                    Matrix4x4 localAnchor = actor.inverse * anchor.localToWorldMatrix;
                    Matrix4x4 world = actor * PhysicsShapeDrawing.Matrix(localAnchor, body.FollowPosition, body.FollowRotation, shape);
                    using (new Handles.DrawingScope(body.Enabled ? Handles.selectedColor : Handles.secondaryColor, world))
                        PhysicsShapeDrawing.Draw(shape);
                }
            }
        }

        private static void DrawCapsule(CapsuleShape shape, Color color)
        {
            using (new Handles.DrawingScope(color))
            {
                Vector3 top = PhysicsGizmos.Vector(shape.Top), bottom = PhysicsGizmos.Vector(shape.Bottom);
                float radius = shape.Radius.ToFloat();
                Handles.DrawWireDisc(top, Vector3.up, radius);
                Handles.DrawWireDisc(bottom, Vector3.up, radius);
                foreach (Vector3 normal in new[] { Vector3.forward, Vector3.right })
                {
                    Vector3 axis = Vector3.Cross(Vector3.up, normal);
                    Handles.DrawWireArc(top, normal, axis, 180, radius);
                    Handles.DrawWireArc(bottom, normal, axis, -180, radius);
                    Handles.DrawLine(top + axis * radius, bottom + axis * radius);
                    Handles.DrawLine(top - axis * radius, bottom - axis * radius);
                }
            }
        }
    }
}
