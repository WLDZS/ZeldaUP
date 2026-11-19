using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Zelda.Simulation.Events;

/// <summary>设备与焦点桥接；由所属输入系统在根的画面阶段读取。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class PlayerInputReader : MonoBehaviour
{
    [SerializeField] private RootProcMono rootProc;
    [SerializeField] private MobileJoystick moveStick;
    [SerializeField, Min(0f), Tooltip("手柄满幅转镜头的参考像素/秒；之后使用相机的度/像素灵敏度。")]
    private float gamepadLookPixelsPerSecond = 1000f;

    // UI 拖拽屏蔽
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private bool draggingUI;
    private bool mouseAttackHeld;
    private bool mouseAttackBlocked;
    private int lookTouchId = -1;
    private bool paused;
    private MobileControls mobileControls;
    private System.IDisposable stoppedSubscription;

    // 设备动作
    private InputAction moveAction;
    private InputAction runAction;
    private InputAction jumpAction;
    private InputAction lookAction;
    private InputAction attackAction;
    private InputAction interactAction;
    internal ClientRoot Root => rootProc.Root;
    internal Vector2 MoveInput => moveStick != null && moveStick.IsPressed ? moveStick.Value : moveAction.ReadValue<Vector2>();
    internal bool MoveUsesAnalog => (moveStick != null && moveStick.IsPressed) ||
        moveAction.activeControl?.device is Gamepad || moveAction.activeControl?.device is Joystick;
    internal bool RunPressed => runAction.IsPressed();
    internal bool JumpPressed => jumpAction.WasPressedThisFrame();
    internal bool InteractPressed => interactAction.WasPressedThisFrame();
    internal bool SheathPressed => Keyboard.current?.xKey.wasPressedThisFrame == true
        || Gamepad.current?.buttonEast.wasPressedThisFrame == true;
    internal bool UseSupplyPressed => Keyboard.current?.qKey.wasPressedThisFrame == true
        || Gamepad.current?.dpad.up.wasPressedThisFrame == true;
    internal bool ThrowPressed => Keyboard.current?.fKey.wasPressedThisFrame == true
        || Gamepad.current?.rightShoulder.wasPressedThisFrame == true;
    internal bool ThrowHeld => Keyboard.current?.fKey.isPressed == true
        || Gamepad.current?.rightShoulder.isPressed == true;
    internal bool AttackHeld => mouseAttackHeld || (mobileControls != null && mobileControls.AttackHeld)
        || ReadBoundAttackButton(pressedThisFrame: false);
    internal bool CanReadInput => isActiveAndEnabled && Application.isFocused && !paused && rootProc.Root.IsRunning;
    internal bool AttackPressed => (mouseAttackHeld && Mouse.current?.leftButton.wasPressedThisFrame == true)
        || ReadBoundAttackButton(pressedThisFrame: true);

    private bool ReadBoundAttackButton(bool pressedThisFrame)
    {
        if (!attackAction.enabled) return false;
        // 指针走已有的 UI 门禁和触屏按钮；其他绑定各自读取，避免被按着的指针抢占。
        foreach (InputControl control in attackAction.controls)
        {
            if (control is ButtonControl button && button.device is not Pointer
                && (pressedThisFrame ? button.wasPressedThisFrame : button.isPressed))
                return true;
        }
        return false;
    }

    private void OnEnable()
    {
        draggingUI = false;
        mouseAttackHeld = false;
        mouseAttackBlocked = Mouse.current?.leftButton.isPressed == true;
        lookTouchId = -1;
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        runAction = InputSystem.actions.FindAction("Player/Sprint", throwIfNotFound: true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
        lookAction = InputSystem.actions.FindAction("Player/Look", throwIfNotFound: true);
        attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
        interactAction = InputSystem.actions.FindAction("Player/Interact", throwIfNotFound: true);
        mobileControls = moveStick != null ? moveStick.GetComponentInParent<MobileControls>(true) : null;
        mobileControls?.BindReader(this);
        rootProc.Root.Input.SetReader(this);
        stoppedSubscription = rootProc.Root.Events.Subscribe<SimulationStopped>(_ => ClearDeviceInput());
    }

    internal Vector2 ReadLookInput()
    {
        if (!CanReadInput)
        {
            draggingUI = false;
            mouseAttackHeld = false;
            lookTouchId = -1;
            return Vector2.zero;
        }
        var touchscreen = Touchscreen.current;
        if (touchscreen != null)
        {
            bool ownerStillPressed = false;
            foreach (var touch in touchscreen.touches)
            {
                if (touch.touchId.ReadValue() == lookTouchId && touch.press.isPressed)
                    ownerStillPressed = true;
            }
            // 触点槽可能在一次输入更新里被新手指复用，不能只等旧触点的 Ended。
            if (!ownerStillPressed) lookTouchId = -1;

            foreach (var touch in touchscreen.touches)
            {
                // 按下后同帧移动时 phase 已可能是 Moved，按下边沿仍保留。
                if (lookTouchId < 0 && touch.press.wasPressedThisFrame && touch.press.isPressed &&
                    !IsOverUI(touch.startPosition.ReadValue()))
                {
                    lookTouchId = touch.touchId.ReadValue();
                    return Vector2.zero;
                }

                if (touch.touchId.ReadValue() == lookTouchId && touch.press.isPressed)
                    return touch.delta.ReadValue() * (1080f / Mathf.Max(1, Screen.height));
            }
        }
        else
        {
            lookTouchId = -1;
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                draggingUI = IsOverUI(mouse.position.ReadValue());
                mouseAttackHeld = !draggingUI && !mouseAttackBlocked;
            }
            if (!mouse.leftButton.isPressed)
            {
                draggingUI = false;
                mouseAttackHeld = false;
                mouseAttackBlocked = false;
            }
        }
        else mouseAttackHeld = false;
        // 从 UI 开始的鼠标拖拽不转动镜头，拖出摇杆区域后仍保持屏蔽，直到松手。
        Vector2 pointerDelta = mouse != null && !draggingUI ? mouse.delta.ReadValue() : Vector2.zero;
        // 指针是本帧位移，摇杆是持续转向速率；只对摇杆积分时间。
        bool usingStick = lookAction.activeControl?.device is Gamepad
            || lookAction.activeControl?.device is Joystick;
        return usingStick ? lookAction.ReadValue<Vector2>() * gamepadLookPixelsPerSecond * Time.unscaledDeltaTime
            : pointerDelta;
    }

    private bool IsOverUI(Vector2 position)
    {
        if (rootProc.Root.Input.PointerOverOverlay?.Invoke(position) == true) return true;
        var events = EventSystem.current;
        if (events == null) return false;
        events.RaycastAll(new PointerEventData(events) { position = position }, uiHits);
        bool hit = uiHits.Count > 0;
        uiHits.Clear();
        return hit;
    }

    private void OnDisable()
    {
        draggingUI = false;
        mouseAttackHeld = false;
        lookTouchId = -1;
        stoppedSubscription?.Dispose();
        stoppedSubscription = null;
        mobileControls?.UnbindReader(this);
        mobileControls = null;
        if (rootProc != null) rootProc.Root.Input.RemoveReader(this);
    }

    private void OnApplicationPause(bool paused)
    {
        this.paused = paused;
        if (paused) ClearDeviceInput();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) return;
        ClearDeviceInput();
    }

    internal void RequestAttack() => rootProc.Root.Input.RequestAttack(this);

    internal void RequestJump() => rootProc.Root.Input.RequestJump(this);

    public void RequestInteract() => rootProc.Root.Input.RequestInteract(this);
    public void RequestSheath() => rootProc.Root.Input.RequestSheath(this);

    internal void ClearBattleInput()
    {
        mouseAttackHeld = false;
        mouseAttackBlocked = true;
        mobileControls?.ResetControls();
    }

    private void ClearDeviceInput()
    {
        draggingUI = false;
        mouseAttackHeld = false;
        // 焦点恢复时设备同步可能产生按下边沿；旧长按必须先松开再接受。
        mouseAttackBlocked = true;
        lookTouchId = -1;
        mobileControls?.ResetControls();
        rootProc.Root.Input.Blackboard.Clear();
        rootProc.Root.Input.ClearLocalInput();
    }
}
