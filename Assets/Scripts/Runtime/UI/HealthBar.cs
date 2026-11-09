using DG.Tweening;
using UnityEngine;

/// <summary>只显示生命状态；伤害动画按逻辑伤害帧去重，不参与战斗结算。</summary>
[DisallowMultipleComponent]
public sealed class HealthBar : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private UnityEngine.UI.Image fill;
    [SerializeField] private UnityEngine.UI.Image delayedFill;
    [SerializeField] private UnityEngine.UI.Image backing;
    [SerializeField] private Color normalColor = new Color(0.96f, 0.98f, 0.97f, 0.95f);
    [SerializeField] private Color lowHealthColor = new Color(1f, 0.48f, 0.35f, 1f);
    [SerializeField] private Color damageColor = new Color(1f, 0.72f, 0.57f, 1f);

    private Tween fillTween, delayedTween, colorTween, visibilityTween;
    private float health;
    private long newestDamageFrame;
    private bool initialized, visible, lowHealth;

    private void Awake()
    {
        group.interactable = false;
        group.blocksRaycasts = false;
        fill.raycastTarget = delayedFill.raycastTarget = false;
        if (backing != null) backing.raycastTarget = false;
        Clear();
    }

    /// <returns>本次显示是否出现尚未播放过的扣血。</returns>
    public bool SetHealth(float value, float maximum, long damageFrame, bool isLowHealth)
    {
        float ratio = maximum > 0f ? Mathf.Clamp01(value / maximum) : 0f;
        Color restingColor = value <= 0f || isLowHealth ? lowHealthColor : normalColor;
        if (!initialized)
        {
            initialized = true;
            health = value;
            lowHealth = isLowHealth;
            newestDamageFrame = damageFrame;
            fill.fillAmount = delayedFill.fillAmount = ratio;
            fill.color = restingColor;
            return false;
        }

        bool damaged = value < health && damageFrame > newestDamageFrame;
        newestDamageFrame = System.Math.Max(newestDamageFrame, damageFrame);
        if (value == health && lowHealth == isLowHealth) return false;
        health = value;
        lowHealth = isLowHealth;
        fillTween?.Kill();
        delayedTween?.Kill();
        colorTween?.Kill();
        fillTween = fill.DOFillAmount(ratio, 0.14f).SetEase(Ease.OutQuad).SetUpdate(true);
        // 扣血残影稍后追上；恢复或预测纠正直接跟随，不能再次强调同一伤害。
        delayedTween = delayedFill.DOFillAmount(ratio, damaged ? 0.36f : 0.14f)
            .SetDelay(damaged ? 0.16f : 0f).SetEase(Ease.OutQuad).SetUpdate(true);
        if (damaged) fill.color = damageColor;
        colorTween = fill.DOColor(restingColor, damaged ? 0.32f : 0.14f)
            .SetEase(Ease.OutSine).SetUpdate(true);
        return damaged;
    }

    public void SetVisible(bool value, bool immediate = false)
    {
        if (visible == value && !immediate) return;
        visible = value;
        visibilityTween?.Kill();
        if (immediate) group.alpha = value ? 1f : 0f;
        else visibilityTween = group.DOFade(value ? 1f : 0f, value ? 0.12f : 0.3f)
            .SetEase(Ease.OutSine).SetUpdate(true);
    }

    public void Clear()
    {
        fillTween?.Kill();
        delayedTween?.Kill();
        colorTween?.Kill();
        visibilityTween?.Kill();
        fillTween = delayedTween = colorTween = visibilityTween = null;
        initialized = visible = false;
        lowHealth = false;
        health = 0f;
        newestDamageFrame = 0;
        // 场景卸载时，世界解绑可能晚于血条图形销毁。
        if (group != null) group.alpha = 0f;
    }

    private void OnDisable() => Clear();
}
