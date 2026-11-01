#nullable enable

using System;
using System.Diagnostics;
using UnityEngine;
using Zelda.Client.Components;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Events;
using Zelda.Simulation.World;

/// <summary>客户端模拟启动入口：先注册组件，再启动纯 C# 模拟并提供经过的时间。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class RootProcMono : MonoBehaviour
{
    private readonly Stopwatch clock = new Stopwatch();
    private TimeSpan previousTime;
    private IDisposable? startingSubscription;

    private void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Application.targetFrameRate = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
#endif
    }

    private void OnEnable()
    {
        var root = RootProc.Ins;
        startingSubscription ??= root.Events.Subscribe<SimulationStarting>(
            _ => ActorMgr.Ins.ComponentFactory.RegisterAssembly(typeof(PlayerInputComponent).Assembly));
        try
        {
            root.Start();
            // 初始化耗时不计入模拟经过的时间。
            clock.Restart();
            previousTime = TimeSpan.Zero;
        }
        catch
        {
            clock.Stop();
            startingSubscription?.Dispose();
            startingSubscription = null;
            // Started 处理器可能在进入运行状态后失败；停止模拟，同时保留原始启动异常。
            if (root.IsRunning)
            {
                try { root.Stop(); }
                catch (Exception stopError) { UnityEngine.Debug.LogException(stopError, this); }
            }
            throw;
        }
    }

    private void Update()
    {
        TimeSpan now = clock.Elapsed;
        RootProc.Ins.Advance(now - previousTime);
        previousTime = now;
    }

    private void OnDisable()
    {
        clock.Stop();
        try
        {
            RootProc.Ins.Stop();
        }
        finally
        {
            startingSubscription?.Dispose();
            startingSubscription = null;
        }
    }
}
