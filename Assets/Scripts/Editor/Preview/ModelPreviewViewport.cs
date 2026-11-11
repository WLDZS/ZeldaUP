using System;
using UnityEditor;
using UnityEngine;

namespace Zelda.Editor.Preview
{
    /// <summary>独立预览场景、相机和可选交互式 Handles。</summary>
    internal sealed class ModelPreviewViewport : IDisposable
    {
        public PreviewRenderUtility Renderer { get; } = new PreviewRenderUtility();
        private readonly Transform ground;
        private Vector2 orbit = new Vector2(155f, 12f);
        private Vector3 pivot = Vector3.up;
        private float distance = 3.5f;
        private bool disposed;

        public ModelPreviewViewport()
        {
            Renderer.cameraFieldOfView = 30f;
            Renderer.lights[0].intensity = 1.2f;
            Renderer.lights[1].intensity = 0.7f;
            Renderer.ambientColor = new Color(.3f, .3f, .3f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Renderer.AddSingleGO(floor);
            floor.name = "棋盘地面";
            floor.hideFlags = HideFlags.HideAndDontSave;
            ground = floor.transform;
            SetGroundHeight(0f);
            floor.transform.localScale = new Vector3(3.6f, 1, 3.6f);
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/GameAsset/Environment/Materials/CheckerGrid.mat");
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
        }

        public void SetGroundHeight(float height) => ground.position = Vector3.up * (height - .005f);

        public void Frame(Bounds bounds)
        {
            pivot = bounds.center;
            distance = Mathf.Max(1f, bounds.extents.magnitude * 3f);
            orbit = new Vector2(155f, 12f);
        }

        public void Draw(Rect rect, Action drawOverlay = null, bool editable = false)
        {
            if (disposed || rect.width < 2 || rect.height < 2) return;
            var e = Event.current;
            Quaternion rotation = Quaternion.Euler(orbit.y, orbit.x, 0);
            var camera = Renderer.camera;
            camera.transform.position = pivot - rotation * Vector3.forward * distance;
            camera.transform.rotation = rotation;
            camera.aspect = rect.width / rect.height;
            camera.nearClipPlane = .01f; camera.farClipPlane = 200f;
            Renderer.lights[0].transform.rotation = rotation * Quaternion.Euler(35f, -25f, 0f);
            Renderer.lights[1].transform.rotation = rotation * Quaternion.Euler(-10f, 40f, 0f);
            GUI.BeginGroup(rect);
            try
            {
                var localRect = new Rect(0, 0, rect.width, rect.height);
                int control = GUIUtility.GetControlID(FocusType.Passive, localRect);
                bool cameraGesture = e.alt && (e.button == 0 || e.button == 2)
                    || e.button == 2 || (!editable && e.button == 0);
                if (editable && e.type != EventType.Repaint && drawOverlay != null)
                {
                    Handles.SetCamera(localRect, camera);
                    drawOverlay();
                }
                if (e.type == EventType.MouseDown && localRect.Contains(e.mousePosition) && cameraGesture && GUIUtility.hotControl == 0)
                {
                    GUIUtility.hotControl = control; e.Use();
                }
                else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == control)
                {
                    if (e.button == 0) { orbit.x += e.delta.x * .5f; orbit.y = Mathf.Clamp(orbit.y - e.delta.y * .5f, -85f, 85f); }
                    else if (e.button == 2)
                        pivot += (-(rotation * Vector3.right) * e.delta.x + rotation * Vector3.up * e.delta.y) * (distance * .002f);
                    GUI.changed = true; e.Use();
                }
                else if (e.type == EventType.MouseUp && GUIUtility.hotControl == control)
                {
                    GUIUtility.hotControl = 0; e.Use();
                }
                else if (e.type == EventType.ScrollWheel && localRect.Contains(e.mousePosition))
                {
                    distance = Mathf.Clamp(distance * Mathf.Exp(e.delta.y * .04f), .1f, 100f); GUI.changed = true; e.Use();
                }
                if (e.type != EventType.Repaint) return;
                Renderer.BeginPreview(localRect, GUIStyle.none);
                Texture texture;
                try
                {
                    Renderer.Render(allowScriptableRenderPipeline: true, updatefov: false);
                    GL.PushMatrix();
                    try { Handles.SetCamera(camera); drawOverlay?.Invoke(); }
                    finally { GL.PopMatrix(); }
                }
                finally { texture = Renderer.EndPreview(); }
                GUI.DrawTexture(localRect, texture, ScaleMode.StretchToFill, false);
            }
            finally { GUI.EndGroup(); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Renderer.Cleanup();
        }
    }
}
