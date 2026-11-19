using UnityEngine;
using UnityEngine.EventSystems;

namespace Zelda.Client
{
    /// <summary>横屏并排展示风景和表单，窄屏将风景移至上方，交互内容避开屏幕缺口。</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MenuPageLayout : UIBehaviour
    {
        [SerializeField] private UnityEngine.UI.RawImage landscape;
        [SerializeField] private RectTransform sheet;
        [SerializeField] private RectTransform content;
        [SerializeField, Range(.2f, .7f)] private float landscapeWidth = .58f;
        [SerializeField] private Vector2 minimumContent = new Vector2(640, 800);

        private Rect lastSafeArea;

        protected override void OnEnable() => Arrange();
        protected override void OnRectTransformDimensionsChange() => Arrange();

        private void LateUpdate()
        {
            if (Application.isPlaying && lastSafeArea != Screen.safeArea) Arrange();
        }

        private void Arrange()
        {
            if (landscape == null || sheet == null || content == null) return;
            Rect bounds = ((RectTransform)transform).rect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            lastSafeArea = Screen.safeArea;
            bool wide = bounds.width >= bounds.height * 1.12f;
            float split = wide ? Mathf.Clamp(bounds.width * landscapeWidth, 0, Mathf.Max(0, bounds.width - minimumContent.x)) / bounds.width : .74f;
            RectTransform art = landscape.rectTransform;
            art.anchorMin = wide ? Vector2.zero : new Vector2(0, split);
            art.anchorMax = wide ? new Vector2(split, 1) : Vector2.one;
            sheet.anchorMin = wide ? new Vector2(split, 0) : Vector2.zero;
            sheet.anchorMax = wide ? Vector2.one : new Vector2(1, split);
            art.offsetMin = art.offsetMax = sheet.offsetMin = sheet.offsetMax = Vector2.zero;

            Texture texture = landscape.texture;
            if (texture != null && art.rect.height > 0)
            {
                float scale = art.rect.width * texture.height / (art.rect.height * texture.width);
                float w = Mathf.Min(1, scale);
                float h = Mathf.Min(1, 1 / Mathf.Max(.001f, scale));
                landscape.uvRect = new Rect((1 - w) * .21f, (1 - h) * .47f, w, h);
            }

            Vector2 safeMin = Vector2.zero, safeMax = Vector2.one;
            if (Application.isPlaying && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 pixels = new Vector2(Screen.width, Screen.height);
                safeMin = lastSafeArea.min / pixels;
                safeMax = lastSafeArea.max / pixels;
            }
            Vector2 low = Vector2.Max(safeMin, sheet.anchorMin);
            Vector2 high = Vector2.Min(safeMax, sheet.anchorMax);
            Vector2 usable = Vector2.Scale(high - low, bounds.size);
            if (usable.x <= 0 || usable.y <= 0) return;
            float fit = Mathf.Min(1, Mathf.Min(usable.x / minimumContent.x, usable.y / minimumContent.y));
            content.anchorMin = content.anchorMax = Vector2.zero;
            content.pivot = new Vector2(.5f, .5f);
            content.localScale = new Vector3(fit, fit, 1);
            content.sizeDelta = usable / fit;
            content.anchoredPosition = Vector2.Scale((low + high) * .5f - sheet.anchorMin, bounds.size);
        }
    }
}
