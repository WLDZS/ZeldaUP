using DG.Tweening;
using UnityEngine;

/// <summary>显示本人真实体力；消耗与恢复时可见，回满短暂停留后淡出。</summary>
[DisallowMultipleComponent]
public sealed class StaminaBar : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private UnityEngine.UI.Image fill;
    [SerializeField] private UnityEngine.UI.Image backing;
    [SerializeField] private Color normalColor = new Color(.66f, .86f, .78f, .95f);
    [SerializeField] private Color exhaustedColor = new Color(1f, .72f, .4f, 1f);
    [SerializeField] private Color trackColor = new Color(.06f, .12f, .14f, .35f);
    [SerializeField, Min(0f)] private float fullVisibleSeconds = .7f;

    private Tween visibilityTween, fillColorTween, trackColorTween;
    private bool initialized, visible, exhausted, wasFull;
    private float fullSince;

    private void Awake()
    {
        group.interactable = group.blocksRaycasts = false;
        fill.raycastTarget = backing.raycastTarget = false;
        Clear();
    }

    public void SetStamina(float value, float maximum, bool isExhausted)
    {
        if (maximum <= 0f)
        {
            Clear();
            return;
        }
        float ratio = Mathf.Clamp01(value / maximum);
        bool full = ratio >= 1f && !isExhausted;
        float now = Time.unscaledTime;
        if (!initialized) fullSince = float.NegativeInfinity;
        else if (full && !wasFull) fullSince = now;

        // 连续消费与恢复直接读取最终状态，不用追赶动画显示已经不存在的体力。
        fill.fillAmount = ratio;
        if (!initialized || exhausted != isExhausted)
        {
            fillColorTween?.Kill();
            trackColorTween?.Kill();
            Color color = isExhausted ? exhaustedColor : normalColor;
            Color track = isExhausted ? new Color(color.r, color.g, color.b, .35f) : trackColor;
            if (!initialized)
            {
                fill.color = color;
                backing.color = track;
            }
            else
            {
                fillColorTween = fill.DOColor(color, .12f).SetUpdate(true).SetRecyclable(false);
                trackColorTween = backing.DOColor(track, .12f).SetUpdate(true).SetRecyclable(false);
            }
        }
        initialized = true;
        exhausted = isExhausted;
        wasFull = full;
        bool show = !full || now - fullSince < fullVisibleSeconds;
        if (show == visible) return;
        visible = show;
        visibilityTween?.Kill();
        visibilityTween = group.DOFade(show ? 1f : 0f, show ? .12f : .28f)
            .SetEase(Ease.OutSine).SetUpdate(true).SetRecyclable(false);
    }

    public void Clear()
    {
        visibilityTween?.Kill();
        fillColorTween?.Kill();
        trackColorTween?.Kill();
        visibilityTween = fillColorTween = trackColorTween = null;
        initialized = visible = exhausted = wasFull = false;
        fullSince = float.NegativeInfinity;
        if (group != null) group.alpha = 0f;
    }

    private void OnDisable() => Clear();
}
