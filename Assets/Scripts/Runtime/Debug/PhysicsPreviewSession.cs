using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Zelda.Networking.Snapshots;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Commands;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.World;

/// <summary>独立物理预览场景的离线适配器；仍使用 RootProc、SimulationWorld 和 BaseProcMgr。</summary>
public sealed class PhysicsPreviewSession : MonoBehaviour
{
    [SerializeField] private PhysicsActorPreview[] actors = Array.Empty<PhysicsActorPreview>();
    [SerializeField] private PhysicsActorPreview controlledActor;
    private readonly Stopwatch clock = new Stopwatch();
    private TimeSpan previousTime;
    private SimulationWorld world;
    private FixVector3[] initialPositions;
    private Fix64 inputX, inputZ;
    private bool runPressed, resetRequested;
    private bool ownsSimulation;
    private GUIStyle labelStyle;
    public SimulationWorld World => world;
    public PhysicsActorPreview[] Actors => actors;
    public PhysicsActorPreview ControlledActor => controlledActor;
    public void Configure(PhysicsActorPreview[] values, PhysicsActorPreview controlled) { actors = values; controlledActor = controlled; }

    private void OnEnable()
    {
        if (BaseProcMgr.Ins.Count != 0 || RootProc.Ins.IsRunning)
        {
            UnityEngine.Debug.LogError("物理预览场景需要单独打开，当前已有模拟在运行。", this);
            enabled = false; return;
        }
        ownsSimulation = true;
        try
        {
            RootProc.Ins.ResetClock(0, false);
            var configs = new Dictionary<string, ActorConfig>(StringComparer.Ordinal);
            var snapshots = new ActorSnapshot[actors.Length];
            initialPositions = new FixVector3[actors.Length];
            for (int i = 0; i < actors.Length; i++)
            {
                actors[i].ValidateConfig();
                string key = "Preview/" + i;
                configs.Add(key, JsonUtility.FromJson<ActorConfig>(JsonUtility.ToJson(actors[i].Config)));
                initialPositions[i] = actors[i].ReadAuthoringPosition();
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    new TransformComponent { Position = initialPositions[i] }.WriteState(writer);
                    snapshots[i] = new ActorSnapshot(BaseProcMgr.Ins.AllocateId(), key) { Components = new[] {
                        new ComponentSnapshot(nameof(TransformComponent), stream.ToArray()) } };
                }
            }
            world = new SimulationWorld(configs);
            var created = world.SpawnActors(snapshots);
            for (int i = 0; i < actors.Length; i++) { actors[i].Init(created[i]); actors[i].ClearPending(); }
            RootProc.Ins.Tick += OnTick; RootProc.Ins.Start();
            clock.Restart(); previousTime = TimeSpan.Zero;
        }
        catch { enabled = false; throw; }
    }

    private void Update()
    {
        if (world == null) return;
        var keyboard = Keyboard.current;
        int x = 0, z = 0;
        if (Application.isFocused && keyboard != null)
        {
            x = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
            z = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
            runPressed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            resetRequested |= keyboard.rKey.wasPressedThisFrame;
        }
        else runPressed = false;
        inputX = Fix64.FromInt(x); inputZ = Fix64.FromInt(z);
        TimeSpan now = clock.Elapsed;
        try { RootProc.Ins.Advance(now - previousTime); previousTime = now; }
        catch (Exception exception) { enabled = false; UnityEngine.Debug.LogException(exception, this); }
    }

    private void OnTick(long frame, Fix64 deltaTime)
    {
        for (int i = 0; i < actors.Length; i++)
        {
            if (actors[i].PendingConfig || actors[i].PendingPosition) actors[i].ApplyPendingToActor();
            if (!resetRequested) continue;
            actors[i].Actor.Components.Get<TransformComponent>()!.Position = initialPositions[i];
            var movement = actors[i].Actor.Components.Get<PlayerMovementComponent>();
            if (movement != null) movement.Velocity = FixVector3.Zero;
        }
        resetRequested = false;
        controlledActor.Actor.Components.Get<InputBlackboardComponent>()!.SetMove(inputX, inputZ, runPressed);
        world.Step(new FrameCommands { Frame = frame });
    }

    private void OnDisable()
    {
        if (!ownsSimulation) return;
        RootProc.Ins.Stop(); RootProc.Ins.Tick -= OnTick; clock.Stop();
        world?.Clear(); BaseProcMgr.Ins.Clear(); RootProc.Ins.ResetClock(0, false);
        foreach (var value in actors) if (value != null) value.Unbind();
        world = null; ownsSimulation = false;
    }

    private void OnGUI()
    {
        if (world == null) return;
        labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Color.white } };
        GUILayout.BeginArea(new Rect(16, 16, 680, 130), GUI.skin.box);
        GUILayout.Label("定点物理预览 · 64 Tick/s", labelStyle);
        GUILayout.Label("WASD 移动 · Shift 跑步 · R 回到起点", labelStyle);
        var cc = controlledActor.Actor.Components.Get<CharacterControllerComponent>()!;
        GUILayout.Label($"帧 {world.Frame}   接地 {cc.IsGrounded}   碰撞 {cc.LastMove.Flags}", labelStyle);
        GUILayout.Label("选中物体，在 Inspector 或 Scene 手柄中调整碰撞参数。", labelStyle);
        GUILayout.EndArea();
    }
}
