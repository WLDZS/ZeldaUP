using System;
using UnityEditor;
using UnityEngine;
using Zelda.Editor.Preview;

namespace Zelda.Editor.Items
{
    /// <summary>只在独立预览场景中显示静态物品模型，不执行装备或物品逻辑。</summary>
    internal sealed class ItemConfigPreview : IDisposable
    {
        private readonly ModelPreviewViewport viewport = new();
        private GameObject prefab, model;
        private Bounds bounds;
        public string Status { get; private set; } = "未指定可预览模型。";

        public void Refresh(GameObject asset, bool force = false)
        {
            if (prefab == asset && !force) return;
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            prefab = asset; model = null;
            viewport.SetGroundHeight(0f);
            Status = "未指定可预览模型。";
            if (asset == null) return;
            try
            {
                model = viewport.Renderer.InstantiatePrefabInScene(asset);
                model.hideFlags = HideFlags.HideAndDontSave;
                foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var cloth in model.GetComponentsInChildren<Cloth>(true)) cloth.enabled = false;
                foreach (var source in model.GetComponentsInChildren<AudioSource>(true)) { source.Stop(); source.enabled = false; }
                foreach (var particle in model.GetComponentsInChildren<ParticleSystem>(true)) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; body.detectCollisions = false; }
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                bool found = false;
                bounds = default;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    if (found) bounds.Encapsulate(renderer.bounds); else { bounds = renderer.bounds; found = true; }
                }
                if (!found) bounds = new Bounds(model.transform.position, Vector3.one);
                viewport.SetGroundHeight(bounds.min.y);
                FrameModel();
                Status = found ? asset.name + " · 静态模型预览" : "模型没有可见 Renderer。";
            }
            catch
            {
                if (model != null) UnityEngine.Object.DestroyImmediate(model);
                model = null; prefab = null;
                throw;
            }
        }

        public void FrameModel() => viewport.Frame(bounds);
        public void Draw(Rect rect) => viewport.Draw(rect);

        public void Dispose()
        {
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            model = null; prefab = null;
            viewport.Dispose();
        }
    }
}
