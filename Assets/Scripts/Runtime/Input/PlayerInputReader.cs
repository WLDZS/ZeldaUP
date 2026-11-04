using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>设备与焦点桥接；由所属输入系统在根的画面阶段读取。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class PlayerInputReader : MonoBehaviour
{
    [SerializeField] private RootProcMono rootProc;

    // UI 拖拽屏蔽
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private bool draggingUI;

    // 设备动作
    private InputAction moveAction;
    private InputAction runAction;
    private InputAction jumpAction;
    internal Vector2 MoveInput => moveAction.ReadValue<Vector2>();
    internal bool RunPressed => runAction.IsPressed();
    internal bool JumpPressed => jumpAction.WasPressedThisFrame();

    private void OnEnable()
    {
        draggingUI = false;
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        runAction = InputSystem.actions.FindAction("Player/Sprint", throwIfNotFound: true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
        rootProc.Root.Input.SetReader(this);
    }

    internal Vector2 ReadLookInput()
    {
        if (!Application.isFocused)
        {
            draggingUI = false;
            return Vector2.zero;
        }
        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame)
                draggingUI = IsOverUI(mouse.position.ReadValue());
            if (!mouse.leftButton.isPressed)
                draggingUI = false;
        }
        // 从 UI 开始的鼠标拖拽不转动镜头，拖出摇杆区域后仍保持屏蔽，直到松手。
        return mouse != null && !draggingUI ? mouse.delta.ReadValue() : Vector2.zero;
    }

    private bool IsOverUI(Vector2 position)
    {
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
        if (rootProc != null) rootProc.Root.Input.RemoveReader(this);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) return;
        draggingUI = false;
        rootProc.Root.Input.Blackboard.Clear();
        rootProc.Root.Input.ClearLocalInput();
    }
}
