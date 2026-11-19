using UnityEngine.EventSystems;

/// <summary>触屏动作键：按下即触发，并保存所属触点的持有状态。</summary>
public sealed class MobilePressButton : UnityEngine.UI.Button, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler
{
    private int? pointerId;
    public bool IsHeld => pointerId.HasValue;
    public event System.Action Released;
    public event System.Action<UnityEngine.Vector2> Dragged;

    public override void OnPointerDown(PointerEventData eventData)
    {
        if (pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left
            || !IsActive() || !IsInteractable()) return;
        pointerId = eventData.pointerId;
        base.OnPointerDown(eventData);
        onClick.Invoke();
    }

    public override void OnPointerUp(PointerEventData eventData)
    {
        if (pointerId != eventData.pointerId || eventData.button != PointerEventData.InputButton.Left) return;
        pointerId = null;
        base.OnPointerUp(eventData);
        Released?.Invoke();
    }

    // 抬手不再触发；键盘和手柄跳跃沿用 Player/Jump 动作。
    public override void OnPointerClick(PointerEventData eventData) { }
    public override void OnSubmit(BaseEventData eventData) { }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (pointerId == eventData.pointerId && IsActive() && IsInteractable())
            Dragged?.Invoke(eventData.delta);
    }

    internal void ResetPress() => InstantClearState();

    protected override void InstantClearState()
    {
        bool wasHeld = pointerId.HasValue;
        pointerId = null;
        base.InstantClearState();
        if (wasHeld) Released?.Invoke();
    }
}
