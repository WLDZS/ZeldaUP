using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>固定圆形摇杆；一个触点独占拖动，直接保留输入幅度，不经过虚拟手柄的死区。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class MobileJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler,
    IPointerUpHandler, IInitializePotentialDragHandler, ICanvasRaycastFilter
{
    [SerializeField] private RectTransform handle;
    [SerializeField, Min(1f)] private float movementRadius = 72f;

    private RectTransform area;
    private int? pointerId;

    public Vector2 Value { get; private set; }
    public bool IsPressed => pointerId.HasValue;

    private void Awake() => area = (RectTransform)transform;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (IsPressed || eventData.button != PointerEventData.InputButton.Left) return;
        pointerId = eventData.pointerId;
        UpdateValue(eventData);
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

    public void OnDrag(PointerEventData eventData)
    {
        if (pointerId == eventData.pointerId) UpdateValue(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (pointerId == eventData.pointerId) ResetInput();
    }

    private void UpdateValue(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area,
            eventData.position, eventData.pressEventCamera, out Vector2 local);
        Vector2 offset = Vector2.ClampMagnitude(local - area.rect.center, movementRadius);
        handle.anchoredPosition = offset;
        Value = offset / movementRadius;
    }

    public bool IsRaycastLocationValid(Vector2 position, Camera eventCamera)
    {
        var rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, position, eventCamera, out Vector2 local);
        float radius = Mathf.Min(rect.rect.width, rect.rect.height) * 0.5f;
        return (local - rect.rect.center).sqrMagnitude <= radius * radius;
    }

    public void ResetInput()
    {
        pointerId = null;
        Value = Vector2.zero;
        handle.anchoredPosition = Vector2.zero;
    }

    private void OnDisable() => ResetInput();
}
