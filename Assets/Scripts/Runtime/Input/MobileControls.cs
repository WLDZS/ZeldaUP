using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>触屏操作面板的显示、安全区域及后台输入清理。</summary>
[DisallowMultipleComponent]
public sealed class MobileControls : MonoBehaviour
{
    [SerializeField, InspectorName("安全区域")]
    private RectTransform safeArea;

    [SerializeField, InspectorName("移动摇杆")]
    private MobileJoystick moveStick;

    [SerializeField, InspectorName("攻击按钮")]
    private UnityEngine.UI.Button attackButton;

    [SerializeField, InspectorName("跳跃按钮")]
    private MobilePressButton jumpButton;

    [SerializeField, InspectorName("编辑器预览")]
    [Tooltip("进入运行时显示触屏操作面板，方便用鼠标预览；手机端始终显示。")]
    private bool showInEditor = true;

    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private PlayerInputReader reader;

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

    private void OnEnable()
    {
        attackButton.onClick.AddListener(Attack);
        jumpButton.onClick.AddListener(Jump);
    }

    internal void BindReader(PlayerInputReader value) => reader = value;

    internal void UnbindReader(PlayerInputReader value)
    {
        if (reader == value) reader = null;
    }

    private void Attack() => reader?.RequestAttack();

    private void Jump() => reader?.RequestJump();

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
        if (!focused) ResetControls();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ResetControls();
    }

    private void OnDisable()
    {
        attackButton.onClick.RemoveListener(Attack);
        jumpButton.onClick.RemoveListener(Jump);
        ResetControls();
    }

    internal void ResetControls()
    {
        // 切到后台时可能收不到松手事件，主动归零，避免返回后继续移动。
        moveStick.ResetInput();
        jumpButton.ResetPress();
        var pointer = new PointerEventData(EventSystem.current);
        attackButton.OnPointerUp(pointer);
        attackButton.OnPointerExit(pointer);
    }
}
