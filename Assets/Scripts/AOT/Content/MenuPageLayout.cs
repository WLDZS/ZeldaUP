using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Zelda.Client
{
    /// <summary>横屏并排展示风景和表单，窄屏将风景移至上方，交互内容避开屏幕缺口。</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MenuPageLayout : UIBehaviour
    {
        [SerializeField] private UnityEngine.UI.RawImage landscape;
        [SerializeField] private RectTransform caption;
        [SerializeField] private RectTransform wordmark;
        [SerializeField] private CanvasGroup landscapeShade;
        [SerializeField] private MenuFrostedGlass glass;
        [SerializeField] private bool panelOnLeft;
        [SerializeField] private bool revealOnEnter;
        [SerializeField, Min(.01f)] private float revealDuration = 1.5f;
        [SerializeField] private RectTransform sheet;
        [SerializeField] private RectTransform content;
        [SerializeField, Range(.2f, .7f)] private float landscapeWidth = .58f;
        [SerializeField] private Vector2 minimumContent = new Vector2(640, 800);

        private Rect lastSafeArea;
        private Vector2? restingWordmarkSize;
        private Sequence transition;
        private MenuPanelEntrance[] foreground;

        public bool HasPendingTransition => transition.IsActive();

        // 只需把幕布的轮廓和字标尺寸带过单场景加载，风景由两页以相同方式裁切。
        public readonly struct Backdrop
        {
            internal readonly Vector2 GlassProfile;
            internal readonly Vector2 WordmarkSize;

            internal Backdrop(Vector2 profile, Vector2 size)
            {
                GlassProfile = profile;
                WordmarkSize = size;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Arrange();
            if (!Application.IsPlaying(gameObject) || !revealOnEnter) return;
            PrepareEntrance();
            PlayPreparedEntrance();
        }

        // 首次 Login 在 Boot 背后停在全遮盖的首帧，交接后两页按相同的时间线揭幕。
        public void PrepareEntrance()
        {
            if (glass == null) return;
            foreground = GetComponentsInChildren<MenuPanelEntrance>().Where(p => p.AfterPageReveal && p.enabled).ToArray();
            if (!revealOnEnter && foreground.Length == 0) return; // 旧登录场景没有可随幕布隐藏的前景组。
            BeginTransition();
            transition.Pause();
            glass.SetReveal(0f);
            transition.Append(DOVirtual.Float(0f, 1f, revealDuration, glass.SetReveal).SetEase(Ease.InOutSine));

            float backgroundEnd = transition.Duration();
            foreach (var panel in foreground)
                transition.Insert(backgroundEnd, panel.CreateEntrance());
        }

        public void PlayPreparedEntrance() => transition?.Play();

        public void PlayExitTo(MenuPageLayout next)
        {
            if (foreground == null) return;
            BeginTransition();
            const float readyHold = .35f;
            transition.AppendInterval(readyHold);
            InsertExits(foreground, readyHold);
            // 前景退尽后收至下一页的暖白首帧，换 Canvas 时两帧颜色一致。
            if (next != null && next.HasPendingTransition)
                transition.Append(DOVirtual.Float(0f, 1f, .5f, glass.SetCover).SetEase(Ease.Linear));
        }

        public Backdrop? PlayFormExit()
        {
            if (wordmark == null || landscapeShade == null || glass == null) return null;
            BeginTransition(finishCurrent: false);
            var backdrop = new Backdrop(glass.Profile, wordmark.sizeDelta);
            glass.BlendFrom(backdrop.GlassProfile, 0f);
            foreground = ContentStages(includeInactive: false);
            InsertExits(foreground, 0f);
            transition.Insert(0f, landscapeShade.DOFade(0f, .82f).SetEase(Ease.InOutSine));
            return backdrop;
        }

        public void EnterFrom(Backdrop previous)
        {
            if (wordmark == null || landscapeShade == null || glass == null) return;
            BeginTransition();
            const float backdropDuration = 1.05f;
            landscapeShade.alpha = 0f;
            BlendBackdrop(previous, backdropDuration);
            // 原房间可能在轮询后才恢复。两个面板从同一时刻入场，即使此刻其中一个还未启用。
            foreach (var panel in ContentStages(includeInactive: true))
                transition.Insert(backdropDuration, panel.CreateEntrance());
        }

        public void RestoreForm()
        {
            BeginTransition(finishCurrent: false);
            BlendBackdrop(new Backdrop(glass.Profile, wordmark.sizeDelta), .4f);
            foreach (var panel in foreground)
                transition.Join(panel.RestoreAfterExit());
        }

        private MenuPanelEntrance[] ContentStages(bool includeInactive) =>
            content.GetComponentsInChildren<MenuPanelEntrance>(includeInactive)
                .Where(p => p.enabled && (p.transform == content || p.AfterPageReveal)).ToArray();

        private void BlendBackdrop(Backdrop previous, float duration)
        {
            restingWordmarkSize ??= wordmark.sizeDelta;
            wordmark.sizeDelta = previous.WordmarkSize;
            glass.BlendFrom(previous.GlassProfile, 0f);
            transition.Append(DOVirtual.Float(0f, 1f, duration, t => glass.BlendFrom(previous.GlassProfile, t))
                .SetEase(Ease.InOutSine));
            transition.Join(wordmark.DOSizeDelta(restingWordmarkSize.Value, duration).SetEase(Ease.InOutSine));
            transition.Join(landscapeShade.DOFade(1f, duration).SetEase(Ease.InOutSine));
        }

        private void InsertExits(MenuPanelEntrance[] panels, float start)
        {
            if (panels.Length == 0) return;
            float end = panels.Max(p => p.EndTime);
            foreach (var panel in panels)
                transition.Insert(start + end - panel.EndTime, panel.CreateExit());
        }

        private void BeginTransition(bool finishCurrent = true)
        {
            if (finishCurrent) transition?.Complete(withCallbacks: true);
            else transition?.Kill();
            transition = DOTween.Sequence().SetUpdate(true).SetAutoKill(true).SetRecyclable(false)
                .OnKill(() => transition = null);
        }

        protected override void OnDisable()
        {
            transition?.Complete(withCallbacks: true);
            if (glass != null) glass.SetReveal(1f);
            base.OnDisable();
        }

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
            float split = wide
                ? Mathf.Clamp(bounds.width * landscapeWidth, 0, Mathf.Max(0, bounds.width - minimumContent.x)) / bounds.width
                : Mathf.Clamp(minimumContent.y / bounds.height + .04f, .58f, .74f);
            RectTransform art = landscape.rectTransform;
            // 旧版资源包把风景和题字放在同一块区域，新版只将题字限制在露出的风景内。
            RectTransform artFrame = caption != null ? caption : art;
            if (wide)
            {
                artFrame.anchorMin = new Vector2(panelOnLeft ? 1f - split : 0f, 0f);
                artFrame.anchorMax = new Vector2(panelOnLeft ? 1f : split, 1f);
                sheet.anchorMin = new Vector2(panelOnLeft ? 0f : split, 0f);
                sheet.anchorMax = new Vector2(panelOnLeft ? 1f - split : 1f, 1f);
            }
            else
            {
                artFrame.anchorMin = new Vector2(0f, split);
                artFrame.anchorMax = Vector2.one;
                sheet.anchorMin = Vector2.zero;
                sheet.anchorMax = new Vector2(1f, split);
            }
            artFrame.offsetMin = artFrame.offsetMax = sheet.offsetMin = sheet.offsetMax = Vector2.zero;

            Texture texture = landscape.texture;
            if (texture != null && art.rect.height > 0)
            {
                float scale = art.rect.width * texture.height / (art.rect.height * texture.width);
                float w = Mathf.Min(1, scale);
                float h = Mathf.Min(1, 1 / Mathf.Max(.001f, scale));
                float focusX = wide ? .21f : .12f;
                landscape.uvRect = new Rect((1 - w) * focusX, (1 - h) * .47f, w, h);
            }
            if (glass != null) glass.SetLandscape(landscape, wide, split, panelOnLeft);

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
