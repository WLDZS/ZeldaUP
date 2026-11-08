using DG.Tweening;
using UnityEngine;

/// <summary>空心闲置环与激活圆盘平滑切换；方向弧只跟随输入，不参与移动计算。</summary>
[DisallowMultipleComponent]
public sealed class MobileJoystickFeedback : MonoBehaviour
{
    [SerializeField] private CanvasGroup idleRing;
    [SerializeField] private CanvasGroup activeArea;
    [SerializeField] private CanvasGroup directionArc;
    [SerializeField, Min(.01f)] private float pressDuration = .18f;
    [SerializeField, Min(.01f)] private float releaseDuration = .26f;

    private Sequence motion;
    private Tween turn;
    private bool pressed;

    private float CollapsedScale => ((RectTransform)idleRing.transform).rect.width
        / ((RectTransform)activeArea.transform).rect.width;

    private void OnEnable() => ResetFeedback();

    internal void SetPressed(bool value)
    {
        if (pressed == value) return;
        pressed = value;
        motion?.Kill();
        if (!value) turn?.Kill();
        float duration = value ? pressDuration : releaseDuration;
        motion = DOTween.Sequence()
            .Join(idleRing.DOFade(value ? 0f : 1f, duration))
            .Join(idleRing.transform.DOScale(value ? 1f / CollapsedScale : 1f, duration))
            .Join(activeArea.DOFade(value ? 1f : 0f, duration))
            .Join(activeArea.transform.DOScale(value ? 1f : CollapsedScale, duration))
            .SetEase(Ease.InOutSine)
            .SetUpdate(true)
            .SetRecyclable(false)
            .OnKill(() => motion = null);
    }

    internal void SetDirection(Vector2 value)
    {
        turn?.Kill();
        bool moving = value.sqrMagnitude > .0001f;
        directionArc.alpha = moving ? 1f : 0f;
        if (!moving) return;
        float angle = -Mathf.Atan2(value.x, value.y) * Mathf.Rad2Deg;
        turn = directionArc.transform.DOLocalRotate(new Vector3(0f, 0f, angle), .07f, RotateMode.Fast)
            .SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false)
            .OnKill(() => turn = null);
    }

    internal void ResetFeedback()
    {
        pressed = false;
        motion?.Kill();
        turn?.Kill();
        // 编辑器装配新组件引用前也可能收到禁用回调。
        if (idleRing == null || activeArea == null || directionArc == null) return;
        idleRing.alpha = 1f;
        idleRing.transform.localScale = Vector3.one;
        activeArea.alpha = 0f;
        activeArea.transform.localScale = Vector3.one * CollapsedScale;
        directionArc.alpha = 0f;
        directionArc.transform.localRotation = Quaternion.identity;
    }

    private void OnDisable() => ResetFeedback();
}
