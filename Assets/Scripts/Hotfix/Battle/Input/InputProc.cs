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
    public Vector2 LookInput { get; private set; }
    // OnGUI 覆盖层不参与 EventSystem 射线，提供同一根内的指针区域判断。
    internal Func<Vector2, bool> PointerOverOverlay { get; set; }
    public override int UpdateOrder => -100;
    public bool BattleInputEnabled { get; private set; } = true;

    // 本地玩家绑定与待发送输入
    private InputStateComp inputState;
    private InventoryComp inventory;
    private long playerId;
    private long jumpSequence;
    private long attackSequence;
    private long interactSequence;
    private long sheathSequence;
    private long useItemSequence;
    private long throwItemSequence;
    private bool touchThrowHeld;
    private bool blockHeldThrow;
    private bool blockHeldAttack;
    private Vector2 throwLookDelta;
    private int clearedFrame = -1;

    internal void SetReader(PlayerInputReader value)
    {
        reader = value;
        ClearLocalInput();
        LookInput = Vector2.zero;
    }

    internal void RemoveReader(PlayerInputReader value)
    {
        if (reader != value) return;
        reader = null;
        ClearLocalInput();
        LookInput = Vector2.zero;
    }

    public void Update(TimeSpan elapsed)
    {
        reader?.SamplePointerFrame();
        Vector2 look = reader == null ? Vector2.zero : reader.ReadLookInput();
        LookInput = look + throwLookDelta;
        throwLookDelta = Vector2.zero;
    }

    public void BindPlayer(ActorBase actor, long id)
    {
        InputStateComp nextInput = actor?.Components.Get<InputStateComp>();
        if (actor == null) id = 0;
        // 同一个逻辑实例重复通知不丢弃尚未发送的输入；真正换角色才重新对齐。
        if (ReferenceEquals(inputState, nextInput) && playerId == id) return;
        inputState = nextInput;
        inventory = actor?.Components.Get<InventoryComp>();
        playerId = id;
        ClearLocalInput();
    }

    /// <summary>按已确认的比赛身份开放战斗操作；观战仍保留独立的视角输入。</summary>
    public void SetBattleInputEnabled(bool enabled)
    {
        if (BattleInputEnabled == enabled) return;
        BattleInputEnabled = enabled;
        ClearLocalInput();
        reader?.ClearBattleInput();
    }

    /// <summary>网络协调后每画面调用一次；同一命令供本画面的全部新 Tick 复用。</summary>
    public PlayerMove? CollectMoveInput(Vector3 movementForward, Vector3 aimForward)
    {
        if (inputState == null || !BattleInputEnabled) return null;
        if (reader == null || !reader.CanReadInput)
        {
            ClearLocalInput();
            return new PlayerMove(playerId, inputState.Input.WithZeroMotion(sheathSequence: sheathSequence));
        }
        if (reader.AttackPressed) RequestAttack();
        if (reader.JumpPressed) RequestJump();
        if (reader.InteractPressed) RequestInteract();
        if (reader.SheathPressed) RequestSheath();
        if (reader.UseSupplyPressed) RequestUseSupply();
        if (!reader.ThrowHeld && !touchThrowHeld) blockHeldThrow = false;
        if (reader.ThrowPressed && !blockHeldThrow) BeginThrow();
        bool attackHeld = reader.AttackHeld;
        if (!attackHeld) blockHeldAttack = false;
        return CreateMove(reader.MoveInput, reader.RunPressed || reader.MoveUsesAnalog, movementForward,
            attackHeld && !blockHeldAttack, aimForward);
    }

    private PlayerMove CreateMove(Vector2 move, bool runPressed, Vector3 cameraForward, bool attackHeld, Vector3 aimForward)
    {
        // 模拟摇杆的完整范围对应跑步速度；键盘仍以 Shift 选择走跑。
        move = Vector2.ClampMagnitude(move, 1f);
        Vector3 forward = new Vector3(cameraForward.x, 0f, cameraForward.z).normalized;
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        Vector3 direction = right * move.x + forward * move.y;
        var fixedDirection = new FixVector3(Fix64.FromFloat(Mathf.Clamp(direction.x, -1f, 1f)), Fix64.Zero,
            Fix64.FromFloat(Mathf.Clamp(direction.z, -1f, 1f)));
        // 原位快照恢复可能推进模拟序号；没有新 Tick 时仍保留已采集的按下请求。
        jumpSequence = System.Math.Max(jumpSequence, inputState.Input.JumpSequence);
        attackSequence = System.Math.Max(attackSequence, inputState.Input.AttackSequence);
        interactSequence = System.Math.Max(interactSequence, inputState.Input.InteractSequence);
        sheathSequence = System.Math.Max(sheathSequence, inputState.Input.SheathSequence);
        useItemSequence = System.Math.Max(useItemSequence, inputState.Input.UseItemSequence);
        throwItemSequence = System.Math.Max(throwItemSequence, inputState.Input.ThrowItemSequence);
        var aim = new FixVector3(inputState.Input.ThrowX, inputState.Input.ThrowY, inputState.Input.ThrowZ);
        // 按下边沿尚未采用时就采样，松手后继续更新到物品实际离手。其余帧沿用已采用的方向。
        if (throwItemSequence > inputState.Input.ThrowItemSequence || (inventory?.IsThrowing == true && !inventory.Throw.Released))
        {
            Vector3 direction3D = aimForward.sqrMagnitude > .0001f ? aimForward.normalized : forward;
            aim = new FixVector3(Fix64.FromFloat(Mathf.Clamp(direction3D.x, -1f, 1f)),
                Fix64.FromFloat(Mathf.Clamp(direction3D.y, -1f, 1f)),
                Fix64.FromFloat(Mathf.Clamp(direction3D.z, -1f, 1f)));
        }
        var input = new PlayerInput(fixedDirection.X, fixedDirection.Z, runPressed, jumpSequence, attackSequence,
            attackHeld: attackHeld, interactSequence: interactSequence, sheathSequence: sheathSequence,
            useItemSequence: useItemSequence, throwItemSequence: throwItemSequence,
            throwX: aim.X, throwZ: aim.Z, throwY: aim.Y, throwHeld: (reader.ThrowHeld || touchThrowHeld) && !blockHeldThrow);
        return new PlayerMove(playerId, input);
    }

    /// <summary>键盘、手柄和触屏按钮共用的跳跃入口；序号保留到后续逻辑帧消费。</summary>
    internal void RequestJump()
    {
        if (!CanRequestAction()) return;
        ConsumeEdge(ref jumpSequence, inputState.Input.JumpSequence);
    }

    /// <summary>设备和触屏按钮共用的攻击入口。</summary>
    internal void RequestAttack()
    {
        if (!CanRequestAction()) return;
        ConsumeEdge(ref attackSequence, inputState.Input.AttackSequence);
        blockHeldAttack = false;
    }

    /// <summary>设备与后续交互UI共用的拾取请求；由共享世界选择并确认目标。</summary>
    internal void RequestInteract()
    {
        if (!CanRequestAction()) return;
        ConsumeEdge(ref interactSequence, inputState.Input.InteractSequence);
    }

    /// <summary>键盘与后续UI共用的独立收刀请求，不复用攻击或拾取序号。</summary>
    internal void RequestSheath()
    {
        if (!CanRequestAction()) return;
        ConsumeEdge(ref sheathSequence, inputState.Input.SheathSequence);
    }

    /// <summary>设备和战斗 HUD 共用的补给请求，完成与打断由共享模拟决定。</summary>
    public void RequestUseSupply()
    {
        if (!CanRequestAction()) return;
        ConsumeEdge(ref useItemSequence, inputState.Input.UseItemSequence);
    }

    /// <summary>触屏按下进入瞄准，抬手才投出；键盘/手柄直接采集各自持有状态。</summary>
    public void RequestThrow()
    {
        if (!CanRequestAction()) return;
        touchThrowHeld = true;
        ConsumeEdge(ref throwItemSequence, inputState.Input.ThrowItemSequence);
    }

    public void ReleaseThrow() => touchThrowHeld = false;

    /// <summary>投掷按钮所属触点可同时拖动镜头，保持另一根手指控制移动。</summary>
    public void DragThrowAim(Vector2 screenDelta)
    {
        if (!touchThrowHeld || !CanRequestAction()) return;
        throwLookDelta += screenDelta * (1080f / Mathf.Max(1, Screen.height));
    }

    private bool CanRequestAction() => reader != null && inputState != null && BattleInputEnabled
        && reader.CanReadInput && Time.frameCount != clearedFrame;

    private void BeginThrow()
    {
        if (!CanRequestAction()) return;
        ConsumeEdge(ref throwItemSequence, inputState.Input.ThrowItemSequence);
    }

    internal void ClearDeviceInput()
    {
        LookInput = Vector2.zero;
        ClearLocalInput();
    }

    private static void ConsumeEdge(ref long sequence, long adopted) =>
        sequence = checked(System.Math.Max(sequence, adopted) + 1);

    public void ClearLocalInput()
    {
        jumpSequence = inputState?.Input.JumpSequence ?? 0;
        attackSequence = inputState?.Input.AttackSequence ?? 0;
        interactSequence = inputState?.Input.InteractSequence ?? 0;
        sheathSequence = inputState?.Input.SheathSequence ?? 0;
        useItemSequence = inputState?.Input.UseItemSequence ?? 0;
        throwItemSequence = inputState?.Input.ThrowItemSequence ?? 0;
        // 失焦/暂停是取消，不能把旧长按解释为松手投出。与主动X/B取消共用既有序号。
        if (inputState?.Input.ThrowHeld == true || touchThrowHeld || inventory?.IsThrowing == true)
            sheathSequence = checked(sheathSequence + 1);
        touchThrowHeld = false;
        throwLookDelta = Vector2.zero;
        blockHeldThrow = true;
        // 换角色或清理输入后，仍按住的旧触点必须先松手，不能继承为新角色的蓄力。
        blockHeldAttack = true;
        clearedFrame = Time.frameCount;
    }

    protected internal override void Destroy()
    {
        PointerOverOverlay = null;
        reader = null;
        BindPlayer(null, 0);
        LookInput = Vector2.zero;
    }
}
