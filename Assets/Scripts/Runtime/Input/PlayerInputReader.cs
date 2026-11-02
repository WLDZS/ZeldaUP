using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;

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
    private InputStateComp inputState;
    private long jumpSequence;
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

    /// <summary>绑定本地角色和相机朝向节点；角色切换时丢弃旧角色尚未发送的跳跃。</summary>
    public void BindPlayer(PlayerView view)
    {
        inputState = view == null ? null : view.Actor.Components.Get<InputStateComp>();
        movementReference = view == null ? null : view.CameraTarget;
        ClearInput();
    }

    private PlayerMove? CollectMoveInput()
    {
        // 每画面采样一次；GameClient 将同一条操作命令用于本画面产生的所有新 Tick。
        if (inputState == null) return null;
        if (!Application.isFocused)
        {
            ClearInput();
            return new PlayerMove(gameClient.PlayerId, Fix64.Zero, Fix64.Zero, jumpSequence: jumpSequence);
        }
        return CreateMove(moveAction.ReadValue<Vector2>(), runAction.IsPressed(),
            movementReference.forward, jumpAction.WasPressedThisFrame());
    }

    private PlayerMove CreateMove(Vector2 move, bool runPressed, Vector3 cameraForward, bool jumpPressed)
    {
        Vector3 forward = new Vector3(cameraForward.x, 0f, cameraForward.z).normalized;
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        Vector3 direction = right * move.x + forward * move.y;
        var fixedDirection = new FixVector3(Fix64.FromFloat(direction.x), Fix64.Zero,
            Fix64.FromFloat(direction.z)).Normalized;
        // 原位快照恢复可能推进模拟序号；没有新 Tick 时仍保留已采集的跳跃。
        jumpSequence = System.Math.Max(jumpSequence, inputState.JumpSequence);
        if (jumpPressed) jumpSequence = checked(jumpSequence + 1);
        return new PlayerMove(gameClient.PlayerId, fixedDirection.X, fixedDirection.Z, runPressed, jumpSequence);
    }

    private void ClearInput()
    {
        jumpSequence = inputState?.JumpSequence ?? 0;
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
            ClearInput();
        }
    }
}
