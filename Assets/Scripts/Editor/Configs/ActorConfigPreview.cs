using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zelda.Editor.Physics;
using Zelda.Editor.Preview;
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
                if (string.IsNullOrEmpty(path)) path = key;
                var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
                bool reframe = configName != owner.ConfigName || asset != prefab || reloadModel;
                if (asset != prefab || reloadModel) BuildModel(asset);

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
            if (asset == null) return;
            model = CreateObject("模型 · " + asset.name);
            model.transform.localScale = asset.transform.localScale;
            var transforms = new Dictionary<Transform, Transform> { { asset.transform, model.transform } };
            Transform CopyTransform(Transform source)
            {
                if (transforms.TryGetValue(source, out Transform target)) return target;
                target = CreateObject(source.name).transform;
                target.SetParent(CopyTransform(source.parent), false);
                target.localPosition = source.localPosition;
                target.localRotation = source.localRotation;
                target.localScale = source.localScale;
                transforms.Add(source, target);
                return target;
            }
            foreach (Renderer renderer in asset.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh { name = "预览 · " + renderer.name, hideFlags = HideFlags.HideAndDontSave };
                    ownedMeshes.Add(mesh);
                    skinned.BakeMesh(mesh);
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter)) mesh = filter.sharedMesh;
                else continue;
                if (mesh == null) continue;
                var target = CopyTransform(renderer.transform).gameObject;
                target.AddComponent<MeshFilter>().sharedMesh = mesh;
                target.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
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
            CompareFunction previous = Handles.zTest;
            try
            {
                Handles.zTest = CompareFunction.Always;
                foreach (CompConfig component in owner.Config.Components)
                {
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
                        var controller = owner.Config.Components.FirstOrDefault(c => c.Type == nameof(CharacterControllerComp));
                        if (controller != null)
                            DrawCapsule(shape.Inflated((controller.CharacterController ?? new CharacterControllerConfig()).SkinWidth),
                                new Color(.3f, .9f, .6f, .7f));
                    }
                }
                string selected = owner.SelectedComponentType;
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
