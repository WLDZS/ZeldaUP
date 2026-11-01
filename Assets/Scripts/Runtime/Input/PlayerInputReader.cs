using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Zelda.Client.Components;

/// <summary>采集本地相机与玩家设备输入；在相机更新后、客户端预测前转换移动方向。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class PlayerInputReader : MonoBehaviour
{
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private bool draggingUI;
    private InputAction moveAction;
    private InputAction runAction;
    private InputAction jumpAction;
    private PlayerInputComp playerInput;
    private Transform movementReference;
    private GameClient gameClient;

    private void OnEnable()
    {
        draggingUI = false;
        InputMgr.Ins.Blackboard.Clear();
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        runAction = InputSystem.actions.FindAction("Player/Sprint", throwIfNotFound: true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
        SetClient(gameClient);
    }

    /// <summary>沿用场景 CameraRig 的客户端引用；输入订阅由读取器自己的启停管理。</summary>
    public void SetClient(GameClient client)
    {
        if (isActiveAndEnabled && gameClient != null)
        {
            gameClient.LocalPlayerViewChanged -= BindPlayer;
            gameClient.CollectInput -= CollectMoveInput;
        }
        gameClient = client;
        if (isActiveAndEnabled && gameClient != null)
        {
            gameClient.LocalPlayerViewChanged += BindPlayer;
            gameClient.CollectInput += CollectMoveInput;
            BindPlayer(gameClient.LocalPlayerView);
        }
        else BindPlayer(null);
    }

    private void Update()
    {
        if (!Application.isFocused)
        {
            draggingUI = false;
            InputMgr.Ins.Blackboard.Clear();
            return;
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
        Vector2 look = mouse != null && !draggingUI ? mouse.delta.ReadValue() : Vector2.zero;
        InputMgr.Ins.Blackboard.SetLookInput(look);
    }

    /// <summary>由本地 View 绑定流程提供输入组件和相机朝向节点；离开时清空旧输入。</summary>
    public void BindPlayer(PlayerView view)
    {
        playerInput?.ClearInput();
        playerInput = view == null ? null : view.Actor.Components.Get<PlayerInputComp>();
        movementReference = view == null ? null : view.CameraTarget;
    }

    private void CollectMoveInput()
    {
        // GameClient 在相机完成 Update 后请求采样；同一画面补算多 Tick 时复用这份设备状态。
        if (playerInput == null) return;
        if (!Application.isFocused)
        {
            playerInput.ClearInput();
            return;
        }
        playerInput.SetInput(moveAction.ReadValue<Vector2>(), runAction.IsPressed(), movementReference.forward, jumpAction.WasPressedThisFrame());
    }

    private bool IsOverUI(Vector2 position)
    {
        var events = EventSystem.current;
        if (events == null) return false;
        // 直接使用本帧鼠标位置射线检测，不依赖 EventSystem.Update 的执行先后。
        events.RaycastAll(new PointerEventData(events) { position = position }, uiHits);
        bool hit = uiHits.Count > 0;
        uiHits.Clear();
        return hit;
    }

    private void OnDisable()
    {
        draggingUI = false;
        InputMgr.Ins.Blackboard.Clear();
        if (gameClient != null)
        {
            gameClient.LocalPlayerViewChanged -= BindPlayer;
            gameClient.CollectInput -= CollectMoveInput;
        }
        BindPlayer(null);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            draggingUI = false;
            InputMgr.Ins.Blackboard.Clear();
            playerInput?.ClearInput();
        }
    }
}
