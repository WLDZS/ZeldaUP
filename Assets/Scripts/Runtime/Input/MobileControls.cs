using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

/// <summary>控制触屏摇杆的显示和安全区域；移动输入由 OnScreenStick 写入 Input System。</summary>
[DisallowMultipleComponent]
public sealed class MobileControls : MonoBehaviour
{
    [SerializeField, InspectorName("安全区域")]
    private RectTransform safeArea;

    [SerializeField, InspectorName("移动摇杆")]
    private OnScreenStick moveStick;

    [SerializeField, InspectorName("编辑器预览")]
    [Tooltip("进入运行时显示摇杆，方便用鼠标拖动；手机端始终显示。")]
    private bool showInEditor = true;

    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void Awake()
    {
        bool show = Application.isMobilePlatform || (Application.isEditor && showInEditor);
        safeArea.gameObject.SetActive(show);
        enabled = show;
        if (show) ApplySafeArea();
    }

    private void Update()
    {
        if (Screen.safeArea != lastSafeArea
            || Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y)
            ApplySafeArea();
    }

    private void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        safeArea.anchorMin = new Vector2(lastSafeArea.xMin / Screen.width, lastSafeArea.yMin / Screen.height);
        safeArea.anchorMax = new Vector2(lastSafeArea.xMax / Screen.width, lastSafeArea.yMax / Screen.height);
        safeArea.offsetMin = Vector2.zero;
        safeArea.offsetMax = Vector2.zero;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) ResetStick();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ResetStick();
    }

    private void OnDisable()
    {
        ResetStick();
    }

    private void ResetStick()
    {
        // 切到后台时可能收不到松手事件，主动归零，避免返回后继续移动。
        if (moveStick.control != null)
            moveStick.OnPointerUp(new PointerEventData(EventSystem.current));
    }
}
