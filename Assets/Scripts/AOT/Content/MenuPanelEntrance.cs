using DG.Tweening;
using UnityEngine;

namespace Zelda.Client
{
    /// <summary>菜单内容在页面揭幕完成后或面板启用时显现。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class MenuPanelEntrance : MonoBehaviour
    {
        [SerializeField] private bool afterPageReveal;
        [SerializeField, Min(0f)] private float delay;
        [SerializeField, Min(.01f)] private float duration = .22f;
        [SerializeField] private float rise;
        [SerializeField] private UnityEngine.UI.Selectable initialSelection;

        private CanvasGroup group;
        private RectTransform rect;
        private float restingY;
        private Sequence entrance;

        internal bool AfterPageReveal => afterPageReveal;
        internal float EndTime => delay + duration;

        private void OnEnable()
        {
            if (!afterPageReveal)
                entrance = CreateEntrance().SetUpdate(true).SetRecyclable(false).OnKill(() => entrance = null);
        }

        internal Sequence CreateEntrance()
        {
            entrance?.Complete(withCallbacks: true);
            group = GetComponent<CanvasGroup>();
            rect = (RectTransform)transform;
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
            var sequence = DOTween.Sequence();
            sequence.Insert(delay, group.DOFade(1f, duration).SetEase(Ease.OutSine));
            if (rise != 0f)
            {
                restingY = rect.anchoredPosition.y;
                rect.anchoredPosition -= new Vector2(0f, rise);
                sequence.Insert(delay, rect.DOAnchorPosY(restingY, duration).SetEase(Ease.OutCubic));
            }
            sequence.InsertCallback(delay + duration * .5f, () =>
            {
                group.interactable = group.blocksRaycasts = true;
                if (initialSelection != null && initialSelection.IsInteractable()) initialSelection.Select();
            });
            return sequence;
        }

        internal Tween CreateExit()
        {
            entrance?.Kill();
            group = GetComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            return group.DOFade(0f, duration).SetEase(Ease.InSine);
        }

        internal Tween RestoreAfterExit()
        {
            group.interactable = group.blocksRaycasts = true;
            var fade = group.DOFade(1f, duration).SetEase(Ease.OutSine);
            if (rect == null || rise == 0f) return fade;
            return DOTween.Sequence().Join(fade).Join(rect.DOAnchorPosY(restingY, duration).SetEase(Ease.OutCubic));
        }

        private void OnDisable()
        {
            entrance?.Kill();
            if (group == null) return;
            group.alpha = 1f;
            group.interactable = group.blocksRaycasts = true;
            if (rect != null && rise != 0f) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, restingY);
        }
    }
}
