using UnityEngine;
using UnityEngine.UI;

namespace Zelda.Client
{
    /// <summary>与风景共享裁切，用暖白幕布揭开当前页面的渐变磨砂。</summary>
    [DisallowMultipleComponent]
    public sealed class MenuFrostedGlass : RawImage
    {
        private const float SweepWidth = .19f;
        [SerializeField, Range(.35f, 1f)] private float gradientLength = 1f;
        private bool wide = true;
        private bool panelOnLeft;
        private float split = .59f;
        private Vector2 previousProfile;
        private float profileBlend = 1f;
        // 幕布沿揭幕方向两端的遮盖值。超出 0～1 的部分在着色器里截断，保持羽化边缘的宽度。
        private Vector2 curtainEdges;

        internal Vector2 Profile => Vector2.Lerp(previousProfile, new Vector2(split, gradientLength), profileBlend);

        internal void BlendFrom(Vector2 profile, float progress)
        {
            previousProfile = profile;
            profileBlend = progress;
            SetVerticesDirty();
        }

        internal void SetLandscape(RawImage landscape, bool horizontalLayout, float panelSplit, bool left)
        {
            texture = landscape.texture;
            uvRect = landscape.uvRect;
            wide = horizontalLayout;
            split = panelSplit;
            panelOnLeft = left;
            SetVerticesDirty();
        }

        internal void SetReveal(float progress)
        {
            float sweep = Mathf.Lerp(-SweepWidth * .5f, 1f + SweepWidth * .5f, progress);
            float start = .5f - sweep / SweepWidth;
            curtainEdges = new Vector2(start, start + 1f / SweepWidth);
            SetVerticesDirty();
        }

        internal void SetCover(float coverage)
        {
            curtainEdges = new Vector2(coverage, coverage);
            SetVerticesDirty();
        }

        private float GlassDepth(float x, float y)
        {
            Vector2 profile = Profile;
            float panelStart = wide ? profile.x : 1f - profile.x;
            float clearEnd = Mathf.Max(0f, panelStart - (wide ? .14f : .08f));
            float axis = wide ? (panelOnLeft ? 1f - x : x) : 1f - y;
            return (axis - clearEnd) / ((1f - clearEnd) * profile.y);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);
            Rect rect = GetPixelAdjustedRect();
            UIVertex vertex = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                float x = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
                float y = Mathf.InverseLerp(rect.yMin, rect.yMax, vertex.position.y);
                float alongSweep = panelOnLeft ? 1f - x : x;
                vertex.uv1 = new Vector2(GlassDepth(x, y), Mathf.Lerp(curtainEdges.x, curtainEdges.y, alongSweep));
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
