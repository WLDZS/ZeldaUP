using Zelda.Core;
using System;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;

/// <summary>本地输入系统：保存设备来源、角色绑定与待发送命令；不写入模拟状态。</summary>
public sealed class InputProc : SystemBaseProc, IFrameUpdate
{
    // 设备与相机输入
    private PlayerInputReader reader;
    public InputBlackboard Blackboard { get; } = new InputBlackboard();
    // OnGUI 覆盖层不参与 EventSystem 射线，提供同一根内的指针区域判断。
    internal Func<Vector2, bool> PointerOverOverlay { get; set; }
    public override int UpdateOrder => -100;

    // 本地玩家绑定与待发送输入
    private InputStateComp inputState;
    private long playerId;
    private long jumpSequence;
    private long attackSequence;
    private long interactSequence;
    private long sheathSequence;
    private bool blockHeldAttack;
    private int clearedFrame = -1;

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

    public void Update(TimeSpan elapsed)
    {
        Blackboard.SetLookInput(reader == null ? Vector2.zero : reader.ReadLookInput());
    }

    public void BindPlayer(ActorBase actor, long id)
    {
        InputStateComp nextInput = actor?.Components.Get<InputStateComp>();
        if (actor == null) id = 0;
        // 同一个逻辑实例重复通知不丢弃尚未发送的输入；真正换角色才重新对齐。
        if (ReferenceEquals(inputState, nextInput) && playerId == id) return;
        inputState = nextInput;
        playerId = id;
        ClearLocalInput();
    }

    /// <summary>网络协调后每画面调用一次；同一命令供本画面的全部新 Tick 复用。</summary>
    public PlayerMove? CollectMoveInput(Vector3 movementForward)
    {
        if (reader == null || inputState == null) return null;
        if (!reader.CanReadInput)
        {
            ClearLocalInput();
            return new PlayerMove(playerId, Fix64.Zero, Fix64.Zero, jumpSequence: jumpSequence, attackSequence: attackSequence,
                interactSequence: interactSequence, sheathSequence: sheathSequence);
        }
        if (reader.AttackPressed) RequestAttack(reader);
        if (reader.JumpPressed) RequestJump(reader);
        if (reader.InteractPressed) RequestInteract(reader);
        if (reader.SheathPressed) RequestSheath(reader);
        bool attackHeld = reader.AttackHeld;
        if (!attackHeld) blockHeldAttack = false;
        return CreateMove(reader.MoveInput, reader.RunPressed || reader.MoveUsesAnalog, movementForward,
            attackHeld && !blockHeldAttack);
    }

    private PlayerMove CreateMove(Vector2 move, bool runPressed, Vector3 cameraForward, bool attackHeld)
    {
        // 模拟摇杆的完整范围对应跑步速度；键盘仍以 Shift 选择走跑。
        move = Vector2.ClampMagnitude(move, 1f);
        Vector3 forward = new Vector3(cameraForward.x, 0f, cameraForward.z).normalized;
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        Vector3 direction = right * move.x + forward * move.y;
        var fixedDirection = new FixVector3(Fix64.FromFloat(Mathf.Clamp(direction.x, -1f, 1f)), Fix64.Zero,
            Fix64.FromFloat(Mathf.Clamp(direction.z, -1f, 1f)));
        // 原位快照恢复可能推进模拟序号；没有新 Tick 时仍保留已采集的按下请求。
        jumpSequence = System.Math.Max(jumpSequence, inputState.JumpSequence);
        attackSequence = System.Math.Max(attackSequence, inputState.AttackSequence);
        interactSequence = System.Math.Max(interactSequence, inputState.InteractSequence);
        sheathSequence = System.Math.Max(sheathSequence, inputState.SheathSequence);
        return new PlayerMove(playerId, fixedDirection.X, fixedDirection.Z, runPressed, jumpSequence, attackSequence,
            attackHeld: attackHeld, interactSequence: interactSequence, sheathSequence: sheathSequence);
    }

    /// <summary>键盘、手柄和触屏按钮共用的跳跃入口；序号保留到后续逻辑帧消费。</summary>
    internal void RequestJump(PlayerInputReader source)
    {
        if (reader != source || inputState == null || !source.CanReadInput || Time.frameCount == clearedFrame) return;
        jumpSequence = checked(System.Math.Max(jumpSequence, inputState.JumpSequence) + 1);
    }

    /// <summary>鼠标和触屏按钮共用的攻击入口；非当前读入器或未绑定玩家时丢弃。</summary>
    internal void RequestAttack(PlayerInputReader source)
    {
        if (reader != source || inputState == null || !source.CanReadInput || Time.frameCount == clearedFrame) return;
        attackSequence = checked(System.Math.Max(attackSequence, inputState.AttackSequence) + 1);
        blockHeldAttack = false;
    }

    /// <summary>设备与后续交互UI共用的拾取请求；由共享世界选择并确认目标。</summary>
    internal void RequestInteract(PlayerInputReader source)
    {
        if (reader != source || inputState == null || !source.CanReadInput || Time.frameCount == clearedFrame) return;
        interactSequence = checked(System.Math.Max(interactSequence, inputState.InteractSequence) + 1);
    }

    /// <summary>键盘与后续UI共用的独立收刀请求，不复用攻击或拾取序号。</summary>
    internal void RequestSheath(PlayerInputReader source)
    {
        if (reader != source || inputState == null || !source.CanReadInput || Time.frameCount == clearedFrame) return;
        sheathSequence = checked(System.Math.Max(sheathSequence, inputState.SheathSequence) + 1);
    }

    public void ClearLocalInput()
    {
        jumpSequence = inputState?.JumpSequence ?? 0;
        attackSequence = inputState?.AttackSequence ?? 0;
        interactSequence = inputState?.InteractSequence ?? 0;
        sheathSequence = inputState?.SheathSequence ?? 0;
        // 换角色或清理输入后，仍按住的旧触点必须先松手，不能继承为新角色的蓄力。
        blockHeldAttack = true;
        clearedFrame = Time.frameCount;
    }

    protected override void Destroy()
    {
        PointerOverOverlay = null;
        reader = null;
        BindPlayer(null, 0);
        Blackboard.Clear();
    }
}
