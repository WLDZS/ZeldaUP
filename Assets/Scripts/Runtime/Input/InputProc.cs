using Zelda.Core;
using System;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;

/// <summary>本地输入系统：保存设备来源、角色绑定与待发送命令；不写入模拟状态。</summary>
public sealed class InputProc : SystemBaseProc
{
    // 设备与相机输入
    private PlayerInputReader reader;
    public InputBlackboard Blackboard { get; } = new InputBlackboard();
    public override int UpdateOrder => -100;

    // 本地玩家绑定与待发送输入
    private InputStateComp inputState;
    private long playerId;
    private long jumpSequence;

    internal void SetReader(PlayerInputReader value)
    {
        reader = value;
        ClearLocalInput();
        Blackboard.Clear();
    }

    internal void RemoveReader(PlayerInputReader value)
    {
        if (reader != value) return;
        reader = null;
        ClearLocalInput();
        Blackboard.Clear();
    }

    protected override void Update(TimeSpan elapsed)
    {
        Blackboard.SetLookInput(reader == null ? Vector2.zero : reader.ReadLookInput());
    }

    public void BindPlayer(ActorBase actor, long id)
    {
        InputStateComp nextInput = actor?.Components.Get<InputStateComp>();
        if (actor == null) id = 0;
        // 同一个逻辑实例重复通知不丢弃尚未发送的跳跃；真正换角色才重新对齐。
        if (ReferenceEquals(inputState, nextInput) && playerId == id) return;
        inputState = nextInput;
        playerId = id;
        ClearLocalInput();
    }

    /// <summary>网络协调后每画面调用一次；同一命令供本画面的全部新 Tick 复用。</summary>
    public PlayerMove? CollectMoveInput(Vector3 movementForward)
    {
        if (reader == null || inputState == null) return null;
        if (!Application.isFocused)
        {
            ClearLocalInput();
            return new PlayerMove(playerId, Fix64.Zero, Fix64.Zero, jumpSequence: jumpSequence);
        }
        return CreateMove(reader.MoveInput, reader.RunPressed, movementForward, reader.JumpPressed);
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
        return new PlayerMove(playerId, fixedDirection.X, fixedDirection.Z, runPressed, jumpSequence);
    }

    public void ClearLocalInput() => jumpSequence = inputState?.JumpSequence ?? 0;

    protected override void Destroy()
    {
        reader = null;
        BindPlayer(null, 0);
        Blackboard.Clear();
    }
}
