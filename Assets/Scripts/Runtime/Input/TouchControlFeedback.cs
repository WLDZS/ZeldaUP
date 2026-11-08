using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>只动画控件的图形，固定触摸范围；不参与输入幅度或动作判定。</summary>
[DisallowMultipleComponent]
public sealed class TouchControlFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private RectTransform visual;
    [SerializeField] private CanvasGroup visibility;
    [SerializeField, Range(0f, 1f)] private float idleOpacity = .65f;
    [SerializeField, Range(.8f, 1.1f)] private float pressedScale = .92f;
    [SerializeField, Min(.01f)] private float pressDuration = .08f;
    [SerializeField, Min(.01f)] private float releaseDuration = .22f;

    private int? pointerId;
    private UnityEngine.UI.Selectable selectable;
    private Sequence motion;

    private void Awake() => selectable = GetComponent<UnityEngine.UI.Selectable>();

    private void OnEnable() => ResetFeedback();

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left
            || (selectable != null && !selectable.IsInteractable())) return;
        pointerId = eventData.pointerId;
        Animate(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (pointerId != eventData.pointerId || eventData.button != PointerEventData.InputButton.Left) return;
        pointerId = null;
        Animate(false);
    }

    private void Animate(bool pressed)
    {
        motion?.Kill();
        float duration = pressed ? pressDuration : releaseDuration;
        motion = DOTween.Sequence()
            .Join(visibility.DOFade(pressed ? 1f : idleOpacity, duration))
            .Join(visual.DOScale(pressed ? pressedScale : 1f, duration))
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetRecyclable(false)
            .OnKill(() => motion = null);
    }

    internal void ResetFeedback()
    {
        pointerId = null;
        motion?.Kill();
        // 导入新组件、尚未装配预制体引用时，也可能收到禁用回调。
        if (visibility != null) visibility.alpha = idleOpacity;
        if (visual != null) visual.localScale = Vector3.one;
    }

    private void OnDisable() => ResetFeedback();
}
